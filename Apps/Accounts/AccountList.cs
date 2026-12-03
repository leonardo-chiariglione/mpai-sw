using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Mpai.Accounts;

// THE ONE LIST OF ACCOUNTS (2026-12-03): the EMAIL is the identity and ONE password serves every Thalia App, the MMM included. MPAI as a Service (ThaliaAccounts) and the world of
// the MMM (MInstance) are two programs that keep this same file; every operation reads it again and writes it under a lock of the machine, so neither loses what the other wrote.
// An account is VERIFIED when its email was proved by a code sent to it (Thalia's registration or new password). The MMM makes accounts without such a code: they are unverified,
// open the MMM, and give way to whoever proves the email.
// A password is kept as a salted hash (PBKDF2, SHA-256, 100,000 rounds, 16 bytes of salt, "salt:hash" in base64), never as given.
public sealed record Account(string Email, string Hash, DateTimeOffset Created, bool Verified = false);

public sealed class AccountList
{
    private readonly string? file;
    private readonly Dictionary<string, Account> memory = new(StringComparer.Ordinal);
    private readonly object gate = new();

    // file: where the list is kept; null keeps it in memory (tests).
    public AccountList(string? file) => this.file = file is null ? null : Path.GetFullPath(file);

    // Where the list of this machine's user is.
    public static string DefaultFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MAS", "accounts", "accounts.json");

    public static string Normal(string email) => email.Trim().ToLowerInvariant();

    public Account? Find(string email) => With(list => (list.GetValueOrDefault(Normal(email)), false));

    // Adds the account where the email has none; false where it has one already (which is left as it is).
    public bool Add(string email, string hash, DateTimeOffset created) => With(list =>
    {
        var e = Normal(email);
        if (list.ContainsKey(e)) return (false, false);
        list[e] = new Account(e, hash, created);
        return (true, true);
    });

    // The email proved: the account is this one from now on, whatever was there.
    public void Prove(string email, string hash, DateTimeOffset created) => With(list =>
    {
        var e = Normal(email);
        list[e] = new Account(e, hash, list.TryGetValue(e, out var a) ? a.Created : created, true);
        return (true, true);
    });

    // An account nobody proved is forgotten (a Visitor of the MMM that leaves); a verified one stays.
    public void ForgetUnverified(string email) => With(list =>
    {
        var e = Normal(email);
        var gone = list.TryGetValue(e, out var a) && !a.Verified && list.Remove(e);
        return (gone, gone);
    });

    private T With<T>(Func<Dictionary<string, Account>, (T Result, bool Changed)> act)
    {
        lock (gate)
        {
            if (file is null) return act(memory).Result;
            using var machine = new Mutex(false, "mpai-accounts-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(file.ToLowerInvariant())))[..16]);
            try { if (!machine.WaitOne(TimeSpan.FromSeconds(10))) throw new IOException("the list of accounts is held by another program"); }
            catch (AbandonedMutexException) { }          // the program that held it ended: the lock is this one's
            try
            {
                var list = new Dictionary<string, Account>(StringComparer.Ordinal);
                if (File.Exists(file))
                    foreach (var a in JsonSerializer.Deserialize<List<Account>>(File.ReadAllText(file)) ?? []) list[a.Email] = a;
                var (result, changed) = act(list);
                if (changed)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    var temp = file + ".tmp";
                    File.WriteAllText(temp, JsonSerializer.Serialize(list.Values.OrderBy(a => a.Email).ToList(), new JsonSerializerOptions { WriteIndented = true }));
                    File.Move(temp, file, overwrite: true);
                }
                return result;
            }
            finally { machine.ReleaseMutex(); }
        }
    }

    public static string HashOf(string secret, byte[]? salt = null)
    {
        salt ??= RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(secret), salt, 100_000, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);
    }

    public static bool Verifies(string secret, string kept)
    {
        var parts = kept.Split(':');
        var again = HashOf(secret, Convert.FromBase64String(parts[0])).Split(':')[1];
        return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(again), Convert.FromBase64String(parts[1]));
    }
}
