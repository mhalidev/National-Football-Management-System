using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace NFMS.Infrastructure.Services;

// Redis when configured, in-memory otherwise. Cache failures never break a page.
public class PublicCache
{
    private const string VersionKey = "nfms:public:version";
    private readonly IDistributedCache _cache;
    public PublicCache(IDistributedCache cache) => _cache = cache;

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan ttl)
    {
        var full = "";
        try
        {
            var version = await _cache.GetStringAsync(VersionKey) ?? "0";
            full = $"nfms:public:{version}:{key}";
            var hit = await _cache.GetStringAsync(full);
            if (hit is not null)
            {
                var v = JsonSerializer.Deserialize<T>(hit);
                if (v is not null) return v;
            }
        }
        catch { return await factory(); }

        var value = await factory();
        try
        {
            await _cache.SetStringAsync(full, JsonSerializer.Serialize(value),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl });
        }
        catch { }
        return value;
    }

    public async Task BumpAsync()
    {
        try { await _cache.SetStringAsync(VersionKey, Guid.NewGuid().ToString("N")); } catch { }
    }
}
