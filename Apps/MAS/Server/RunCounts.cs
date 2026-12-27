using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Mpai.Mas.Server;

// HOW MUCH EACH ACCOUNT RUNS (2026-12-27, the user: "put a count on each account and check abnormal counts"): the runs of Apps made in each person's name are counted by day and kept in a
// file. A person who passes the limit of a day is written to the log, and whoever is named is told, once that day and again at each multiple of the limit. Nothing is refused.
public sealed class RunCounts(string? file, int limit, Action<string, int>? tell = null)
{
    private const int DaysKept = 90;
    private readonly object gate = new();
    private Dictionary<string, Dictionary<string, int>>? days;       // day -> email -> runs

    public void Note(string email)
    {
        int count;
        lock (gate)
        {
            days ??= Read();
            var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
            if (!days.TryGetValue(today, out var of)) days[today] = of = new(StringComparer.OrdinalIgnoreCase);
            count = of[email] = of.GetValueOrDefault(email) + 1;
            foreach (var old in days.Keys.OrderDescending().Skip(DaysKept).ToList()) days.Remove(old);
            if (file is not null)
                try { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, JsonSerializer.Serialize(days)); }
                catch (IOException e) { Console.WriteLine($"[Accounts] the counts of runs could not be written: {e.Message}"); }
        }
        if (limit <= 0 || count <= 1 || (count - 1) % limit != 0) return;
        Console.WriteLine($"[Accounts] {DateTime.Now:yyyy-MM-dd HH:mm:ss} ABNORMAL: '{email}' has run Apps {count} times today (limit {limit}).");
        try { tell?.Invoke(email, count); }
        catch (System.Net.Mail.SmtpException e) { Console.WriteLine($"[Accounts] nobody could be told by email: {e.GetBaseException().Message}"); }
    }

    private Dictionary<string, Dictionary<string, int>> Read()
    {
        try
        {
            if (file is not null && File.Exists(file)) return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int>>>(File.ReadAllText(file)) ?? new();
        }
        catch (Exception e) when (e is IOException or JsonException) { Console.WriteLine($"[Accounts] the counts of runs could not be read: {e.Message}"); }
        return new();
    }
}
