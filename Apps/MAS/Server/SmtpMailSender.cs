using System;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;

namespace Mpai.Mas.Server;

// THE MAILBOX THAT SENDS THE CODES (2026-12-03). The Service sends by itself, through the outgoing server (SMTP, STARTTLS) of a mailbox of the project: no mail program of the
// machine is used, so the same works on a server that has none. The settings are in mail.json of the Service, written by Apps\MAS\Service\Set-Mail.ps1, which the person who runs the
// Service starts and where that person types the mailbox's password. The password is kept encrypted for that Windows user (DPAPI), never in clear.
//   { "Host": "pro1.mail.ovh.net", "Port": 587, "User": "...", "From": "...", "Password": "<DPAPI, hexadecimal>" }
#if MPAI_MAIL_INTERNAL
internal sealed class SmtpMailSender : IMailSender
#else
public sealed class SmtpMailSender : IMailSender
#endif
{
    public string Host { get; }
    public int Port { get; }
    public string User { get; }
    public string From { get; }
    private readonly string password;

    private SmtpMailSender(string host, int port, string user, string from, string password)
    {
        Host = host; Port = port; User = user; From = from; this.password = password;
    }

    // null: there is no mail.json. A mail.json that cannot be used is an error, said to whoever starts the Service.
    public static SmtpMailSender? Load(string file)
    {
        if (!File.Exists(file)) return null;
        var j = JsonNode.Parse(File.ReadAllText(file)) ?? throw new InvalidOperationException($"{file} is empty");
        string Need(string name) => (string?)j[name] is { Length: > 0 } v ? v : throw new InvalidOperationException($"{file} has no {name}");
        var user = Need("User");
        return new SmtpMailSender(Need("Host"), (int?)j["Port"] ?? 587, user, (string?)j["From"] is { Length: > 0 } f ? f : user, Decrypt(Need("Password")));
    }

    public void Send(string to, string subject, string body) => Send(to, subject, body, null);

    // replyTo (N-72): the invitations of an MMM Conference are sent from the Service's mailbox; the guests' replies go to the chair.
    public void Send(string to, string subject, string body, string? replyTo)
    {
        using var message = new MailMessage(From, to, subject, body) { SubjectEncoding = Encoding.UTF8, BodyEncoding = Encoding.UTF8 };
        if (!string.IsNullOrWhiteSpace(replyTo)) message.ReplyToList.Add(new MailAddress(replyTo));
        using var smtp = new SmtpClient(Host, Port) { EnableSsl = true, Credentials = new NetworkCredential(User, password), Timeout = 20_000 };
        smtp.Send(message);
    }

    // What PowerShell's ConvertFrom-SecureString writes: the DPAPI blob, in hexadecimal, of the characters in UTF-16.
    private static string Decrypt(string hexadecimal)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The mailbox password of mail.json is encrypted by Windows.");
        var data = Convert.FromHexString(hexadecimal.Trim());
        var pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var input = new Blob { Size = data.Length, Data = pinned.AddrOfPinnedObject() };
            if (!CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out var output))
                throw new InvalidOperationException("The mailbox password of mail.json cannot be decrypted by this Windows user: run Set-Mail.ps1 again.");
            try
            {
                var clear = new byte[output.Size];
                Marshal.Copy(output.Data, clear, 0, output.Size);
                return Encoding.Unicode.GetString(clear);
            }
            finally { LocalFree(output.Data); }
        }
        finally { pinned.Free(); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Blob { public int Size; public IntPtr Data; }
    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr mem);
}
