using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Mpai.Accounts;

namespace Mpai.Mas.Server;

// THE ACCOUNTS OF THALIA ON MPAI AS A SERVICE (N-66, decided 2026-12-02). Using Thalia means being registered; the EMAIL is the identity, and ONE password serves every Thalia App.
//  - Kept as a salted hash (PBKDF2, SHA-256, 100,000 rounds, 16 bytes of salt), never as given - as the Accounts of the MMM do (AllApps\MMM\Instance\MInstance.cs).
//  - REGISTRATION is protected by a second factor: a code sent to the email; the account exists only when the code comes back, so nobody takes another person's email first.
//    A forgotten password is replaced through a code sent to the verified email.
//  - A SESSION: the email and the password are given once (over https only: the HTTP layer refuses anything else); the answer is a token for the session, and the password is not
//    sent again.
//  - GUESSING: each wrong password of a guesser (the address or client that asks) makes it wait longer before the next try (1, 2, 4, 8 s); after MaxWrong wrong ones that guesser
//    is refused for 6 hours. It is the GUESSER that waits, not the account: the person's own sessions go on, and nobody can lock a person out by guessing. A code sent to the
//    account's email lets that guesser in again earlier. While a guesser is refused, even the right password is refused.
// THE LIST IS SHARED with the world of the MMM (Apps\Accounts, 2026-12-03): one password. An account the MMM made is unverified: it enters here only after its email is proved.
// The clock is given (a test moves it); the mail is given (IMailSender: a real sender needs a mailbox of the project, which is not configured here).
public sealed class ThaliaAccounts
{
    public const int MinimumPassword = 8, MaxWrong = 5;
    public static readonly TimeSpan LockFor = TimeSpan.FromHours(6), CodeFor = TimeSpan.FromMinutes(15), SessionFor = TimeSpan.FromHours(12);

    private sealed record Pending(string Hash, string CodeHash, DateTimeOffset Until);
    private sealed record Guessing(int Wrong, DateTimeOffset NotBefore);
    public sealed record Session(string Email, string Client, DateTimeOffset Until);

    private readonly Func<DateTimeOffset> now;
    private readonly IMailSender mail;
    private readonly object gate = new();
    private readonly AccountList accounts;
    private readonly Dictionary<string, Pending> registering = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string CodeHash, DateTimeOffset Until)> recovering = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Email, string CodeHash, DateTimeOffset Until)> unlocking = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Guessing> guessers = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Session> sessions = new(StringComparer.Ordinal);
    // WRONG PASSWORDS ARE ALSO COUNTED FOR EACH ACCOUNT (2026-12-27, the security analysis): counted by sender only, somebody with many addresses could go on guessing one account. From the
    // tenth wrong password in a row, whoever sends it, the account takes one try an hour; the right password, or a new one chosen by email, clears the count.
    public const int MaxWrongForAccount = 10;
    public static readonly TimeSpan AccountLockFor = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<string, Guessing> guessed = new(StringComparer.Ordinal);

    // file: where the accounts are kept (JSON: email, salted hash, when made); null keeps them in memory (tests).
    public ThaliaAccounts(string? file, IMailSender mail, Func<DateTimeOffset>? clock = null)
    {
        accounts = new AccountList(file); this.mail = mail; now = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public static string Normal(string email) => email.Trim().ToLowerInvariant();
    private static bool LooksLikeEmail(string e) => e.Length is > 3 and < 255 && e.IndexOf('@') is > 0 and var at && at < e.Length - 3 && e.IndexOf('.', at) > at + 1 && !e.Any(char.IsWhiteSpace);

    public bool Exists(string email) => accounts.Find(email) is not null;
    // an account whose email was proved with its code
    public bool Proven(string email) => accounts.Find(Normal(email)) is { Verified: true };

    // ---- registration, with the code sent to the email ------------------------------------------------------------------------------------------------------------------
    public (bool Ok, string Message) Register(string email, string password)
    {
        email = Normal(email);
        if (!LooksLikeEmail(email)) return (false, "This is not an email address.");
        if (password.Length < MinimumPassword) return (false, $"The password needs at least {MinimumPassword} characters.");
        var code = Code();
        lock (gate)
        {
            if (accounts.Find(email) is { Verified: true }) return (false, "There is an account for this email already. If the password is forgotten, ask for a new one.");
            registering[email] = new Pending(HashOf(password), HashOf(code), now() + CodeFor);
        }
        mail.Send(email, "Your Thalia registration code", $"The code that confirms your registration to Thalia is {code}. It is valid for 15 minutes. If you did not ask for it, do nothing: no account is made.");
        return (true, "A code was sent to this email: give it to finish the registration.");
    }

    public (bool Ok, string Message) Confirm(string email, string code)
    {
        email = Normal(email);
        lock (gate)
        {
            if (!registering.TryGetValue(email, out var p)) return (false, "No registration of this email is waiting for a code.");
            if (now() > p.Until) { registering.Remove(email); return (false, "The code is no longer valid: register again."); }
            if (!Verifies(code, p.CodeHash)) return (false, "This is not the code that was sent.");
            registering.Remove(email);
            accounts.Prove(email, p.Hash, now());
        }
        return (true, "The account is made.");
    }

    // ---- a session ------------------------------------------------------------------------------------------------------------------------------------------------------
    // guesser: who asks (the client's address, or its MPAI-Client): the one who waits after wrong passwords.
    public (string? Token, string Message, TimeSpan? Wait) Login(string email, string password, string guesser)
    {
        email = Normal(email);
        var t = now();
        if (guessers.TryGetValue(guesser, out var g) && t < g.NotBefore)
            return (null, g.Wrong >= MaxWrong ? "Too many wrong passwords from here: try again later, or ask for a code by email to come in earlier." : "Wait before trying again.", g.NotBefore - t);
        if (guessed.TryGetValue(email, out var a) && t < a.NotBefore)
            return (null, "Too many wrong passwords for this account: try again later, or choose a new password by email.", a.NotBefore - t);
        var account = accounts.Find(email);
        var right = account is not null && Verifies(password, account.Hash);
        if (!right)
        {
            var wrong = (g?.Wrong ?? 0) + 1;
            var wait = wrong >= MaxWrong ? LockFor : TimeSpan.FromSeconds(Math.Pow(2, wrong - 1));
            guessers[guesser] = new Guessing(wrong, t + wait);
            var often = (a?.Wrong ?? 0) + 1;
            guessed[email] = new Guessing(often, often >= MaxWrongForAccount ? t + AccountLockFor : t);
            return (null, "The email or the password is not right.", wait);
        }
        if (!account!.Verified) return (null, "This email is not confirmed yet: ask for a code to give a new password, and the code confirms it.", null);
        guessers.TryRemove(guesser, out _); guessed.TryRemove(email, out _);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        sessions[token] = new Session(email, guesser, t + SessionFor);
        return (token, "Welcome.", null);
    }

    public Session? SessionOf(string? token)
    {
        if (token is null || !sessions.TryGetValue(token, out var s)) return null;
        if (now() > s.Until) { sessions.TryRemove(token, out _); return null; }
        return s;
    }

    public void Logout(string token) => sessions.TryRemove(token, out _);

    // ---- the guesser let in earlier by a code sent to the account's email ---------------------------------------------------------------------------------------------------
    public (bool Ok, string Message) AskUnlock(string email, string guesser)
    {
        email = Normal(email);
        var code = Code();
        lock (gate)
        {
            if (accounts.Find(email) is null) return (true, "If there is an account for this email, a code was sent to it.");        // says nothing of who has an account
            unlocking[guesser] = (email, HashOf(code), now() + CodeFor);
        }
        mail.Send(email, "Your Thalia code", $"Someone could not enter your Thalia account after several wrong passwords. If it is you, this code lets you try again now: {code}. If it is not you, do nothing: your account and your sessions are not touched.");
        return (true, "If there is an account for this email, a code was sent to it.");
    }

    public (bool Ok, string Message) Unlock(string guesser, string code)
    {
        lock (gate)
        {
            if (!unlocking.TryGetValue(guesser, out var u) || now() > u.Until || !Verifies(code, u.CodeHash)) return (false, "This is not the code that was sent.");
            unlocking.Remove(guesser);
        }
        guessers.TryRemove(guesser, out _);
        return (true, "You may try again.");
    }

    // ---- a forgotten password -------------------------------------------------------------------------------------------------------------------------------------------
    public (bool Ok, string Message) Recover(string email)
    {
        email = Normal(email);
        var code = Code();
        lock (gate)
        {
            if (accounts.Find(email) is null) return (true, "If there is an account for this email, a code was sent to it.");
            recovering[email] = (HashOf(code), now() + CodeFor);
        }
        mail.Send(email, "Your new Thalia password", $"The code to give a new password to your Thalia account is {code}. It is valid for 15 minutes. If you did not ask for it, do nothing: your password stays as it is.");
        return (true, "If there is an account for this email, a code was sent to it.");
    }

    public (bool Ok, string Message) Reset(string email, string code, string password)
    {
        email = Normal(email);
        if (password.Length < MinimumPassword) return (false, $"The password needs at least {MinimumPassword} characters.");
        lock (gate)
        {
            if (!recovering.TryGetValue(email, out var r) || now() > r.Until || !Verifies(code, r.CodeHash)) return (false, "This is not the code that was sent.");
            recovering.Remove(email);
            accounts.Prove(email, HashOf(password), now());
            guessed.TryRemove(email, out _);
        }
        foreach (var s in sessions.Where(s => s.Value.Email == email).Select(s => s.Key).ToList()) sessions.TryRemove(s, out _);     // a new password ends the sessions of the old
        return (true, "The new password is set.");
    }

    private static string Code() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    private static string HashOf(string secret) => AccountList.HashOf(secret);
    private static bool Verifies(string secret, string kept) => AccountList.Verifies(secret, kept);
}

// WHO SENDS THE MAIL of the codes. The Service sends no mail unless a sender is configured; without one, the codes are written to an outbox folder of the Service for whoever runs it
// (a test reads them there). Mail to a person is never sent by a test.
public interface IMailSender
{
    void Send(string to, string subject, string body);
    // N-72 (night 2026-12-04): a mail sent for a person (the invitations of the chair of an MMM Conference): the replies go to that person.
    void Send(string to, string subject, string body, string? replyTo) => Send(to, subject, body);
}

public sealed class OutboxMailSender(string? folder = null) : IMailSender
{
    public List<(string To, string Subject, string Body)> Sent { get; } = [];
    public List<string?> ReplyTo { get; } = [];                  // beside Sent, one for each mail
    public void Send(string to, string subject, string body) => Send(to, subject, body, null);
    public void Send(string to, string subject, string body, string? replyTo)
    {
        lock (Sent) { Sent.Add((to, subject, body)); ReplyTo.Add(replyTo); }
        if (folder is null) return;
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.txt"), $"To: {to}\n{(replyTo is null ? "" : $"Reply-To: {replyTo}\n")}Subject: {subject}\n\n{body}\n");
    }

    // The six digits of the last code sent to that address (tests).
    public string? LastCodeTo(string to)
    {
        lock (Sent)
            return Sent.LastOrDefault(m => m.To == ThaliaAccounts.Normal(to)).Body is { } b ? System.Text.RegularExpressions.Regex.Match(b, @"\b\d{6}\b").Value : null;
    }
}
