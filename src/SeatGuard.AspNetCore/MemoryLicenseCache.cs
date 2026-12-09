using Microsoft.Extensions.Caching.Memory;

namespace SeatGuard.AspNetCore;

/// <summary>In-process cache. Fine for one instance; use a distributed cache when you scale out.</summary>
public sealed class MemoryLicenseCache : ILicenseCache
{
    private readonly IMemoryCache _cache;

    public MemoryLicenseCache(IMemoryCache cache)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    public ValueTask<CachedLicense?> GetAsync(string key, CancellationToken cancellationToken) =>
        ValueTask.FromResult(_cache.TryGetValue(key, out CachedLicense? value) ? value : null);

    public ValueTask SetAsync(string key, CachedLicense value, TimeSpan retention, CancellationToken cancellationToken)
    {
        _cache.Set(key, value, retention);
        return ValueTask.CompletedTask;
    }

    public ValueTask RemoveAsync(string key, CancellationToken cancellationToken)
    {
        _cache.Remove(key);
        return ValueTask.CompletedTask;
    }
}
