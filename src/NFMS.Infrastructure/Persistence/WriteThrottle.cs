using System.Collections.Concurrent;

namespace NFMS.Infrastructure.Persistence;

// Per-user write throttle (the Blazor equivalent of rate limiting mutation endpoints).
public static class WriteThrottle
{
    public static int LimitPerMinute { get; set; } = 60;
    private static readonly ConcurrentDictionary<string, (DateTime Start, int Count)> Windows = new();

    public static void Hit(string userId)
    {
        var now = DateTime.UtcNow;
        var w = Windows.AddOrUpdate(userId,
            _ => (now, 1),
            (_, old) => now - old.Start > TimeSpan.FromMinutes(1) ? (now, 1) : (old.Start, old.Count + 1));
        if (w.Count > LimitPerMinute)
            throw new InvalidOperationException("Too many changes in a short time. Please wait a minute and try again.");
    }
}
