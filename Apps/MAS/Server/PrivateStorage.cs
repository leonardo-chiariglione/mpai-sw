using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Mpai.Mas.Server;

// THE PRIVATE STORAGE OF A PERSON ON MPAI AS A SERVICE (N-66, decided 2026-12-02). An area of the App AND of the person (the email) that made it:
//  - kept between sessions, and NOT erased by ForgetOnClose (which stays for the shared gallery): it is a folder of its own, outside the gallery;
//  - read and written only for that App and that person - the Controller of a Module Instance of that App, started by that person, is given this area and no other; the one
//    exception the decision names: HCI reads the descriptors the SAME person registered with ACR (so it recognises that person and nobody else);
//  - the person sees what is kept and deletes it;
//  - 250 KBytes per account in all, every App together: a write that would go beyond is refused with a clear message and nothing is cut.
// Only ASM (the arrangements of the scenes) and ACR (the descriptors of face and voice) keep anything here.
public sealed class PrivateStorage(string root)
{
    public const long Quota = 250 * 1024;
    public static readonly IReadOnlyDictionary<string, string[]> MayAlsoRead = new Dictionary<string, string[]> { ["HCI"] = ["ACR"] };
    public static readonly string[] Keepers = ["ASM", "ACR"];

    private readonly object gate = new();

    // The folder of a person: named by a hash of the email, so the email is not written in the name of a folder.
    private string PersonFolder(string email) => Path.Combine(root, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ThaliaAccounts.Normal(email))))[..32].ToLowerInvariant());
    private string Area(string app, string email) => Path.Combine(PersonFolder(email), Safe(app));

    private static string Safe(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || name.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_' or '.')) || name.StartsWith('.'))
            throw new ArgumentException($"'{name}' is not a name of what is kept (letters, digits, - _ . only)");
        return name;
    }

    public long Used(string email)
    {
        var folder = PersonFolder(email);
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) : 0;
    }

    // Writes what an App keeps for the person; refused (and nothing written) beyond the quota or for an App that keeps nothing.
    public (bool Ok, string Message) Put(string app, string email, string key, byte[] data)
    {
        if (!Keepers.Contains(app)) return (false, $"{app} keeps nothing in the private storage.");
        lock (gate)
        {
            var path = Path.Combine(Area(app, email), Safe(key));
            var before = File.Exists(path) ? new FileInfo(path).Length : 0;
            var after = Used(email) - before + data.Length;
            if (after > Quota)
                return (false, $"The private storage of this account holds at most {Quota / 1024} KB for all the Apps together; {Used(email) / 1024.0:0.#} KB are used, and this would need {(after - Quota) / 1024.0:0.#} KB more. Nothing was written: delete something kept first.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path + ".tmp", data);
            File.Move(path + ".tmp", path, overwrite: true);
            return (true, "Kept.");
        }
    }

    // What an App reads for the person: its own area, or one it may also read (HCI: ACR's).
    public byte[]? Get(string readerApp, string ownerApp, string email, string key)
    {
        if (readerApp != ownerApp && !(MayAlsoRead.TryGetValue(readerApp, out var also) && also.Contains(ownerApp))) throw new UnauthorizedAccessException($"{readerApp} may not read what {ownerApp} keeps.");
        var path = Path.Combine(Area(ownerApp, email), Safe(key));
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    // What is kept for the person: App, name, size - what the person sees in Thalia.
    public IReadOnlyList<(string App, string Key, long Bytes)> List(string email)
    {
        var folder = PersonFolder(email);
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateDirectories(folder).SelectMany(a => Directory.EnumerateFiles(a).Where(f => !f.EndsWith(".tmp", StringComparison.Ordinal))
                        .Select(f => (Path.GetFileName(a), Path.GetFileName(f), new FileInfo(f).Length))).OrderBy(x => x.Item1).ThenBy(x => x.Item2).ToList();
    }

    // The person deletes one thing kept, or everything of an App (key null).
    public bool Delete(string app, string email, string? key)
    {
        lock (gate)
        {
            var area = Area(app, email);
            if (key is null) { if (!Directory.Exists(area)) return false; Directory.Delete(area, recursive: true); return true; }
            var path = Path.Combine(area, Safe(key));
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
    }
}
