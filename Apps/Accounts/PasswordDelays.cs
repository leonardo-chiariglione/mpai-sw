using System;
using System.Collections.Concurrent;

namespace Mpai.Accounts;

// INCREASING DELAYS (2026-12-27, the user: "put increasing delays with increasing number of tries"): wrong passwords are counted for each account. Two may be tried freely; from the third the
// account is not looked at for 2, 4, 8 ... seconds, at most one hour. The right password clears the count. Kept in memory: a restart of the program clears it.
public sealed class PasswordDelays
{
    public const int Free = 2, LongestSeconds = 3600;
    private readonly ConcurrentDictionary<string, (int Wrong, DateTimeOffset NotBefore)> tries = new(StringComparer.OrdinalIgnoreCase);

    // how long the account still waits, or null
    public TimeSpan? Wait(string account) => tries.TryGetValue(account, out var t) && DateTimeOffset.UtcNow < t.NotBefore ? t.NotBefore - DateTimeOffset.UtcNow : null;

    public void Wrong(string account) => tries.AddOrUpdate(account, _ => (1, DateTimeOffset.MinValue), (_, t) =>
    {
        var n = t.Wrong + 1;
        var seconds = n <= Free ? 0 : Math.Min(LongestSeconds, Math.Pow(2, Math.Min(n - Free, 20)));
        return (n, DateTimeOffset.UtcNow.AddSeconds(seconds));
    });

    public void Right(string account) => tries.TryRemove(account, out _);
}
