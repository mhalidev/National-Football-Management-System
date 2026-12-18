using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NFMS.Domain.Entities;

namespace NFMS.Infrastructure.Services;

public class PublicCacheInterceptor : SaveChangesInterceptor
{
    private readonly PublicCache _cache;
    private readonly ConditionalWeakTable<DbContext, object> _dirty = new();
    public PublicCacheInterceptor(PublicCache cache) => _cache = cache;

    private void Mark(DbContext? c)
    {
        if (c is null) return;
        var relevant = c.ChangeTracker.Entries().Any(e =>
            (e.State == EntityState.Added || e.State == EntityState.Modified || e.State == EntityState.Deleted)
            && (e.Entity is Match or MatchEvent or Lineup or LineupPlayer or Team));
        if (relevant) _dirty.AddOrUpdate(c, new object());
    }

    private bool Take(DbContext? c) => c is not null && _dirty.Remove(c);

    public override InterceptionResult<int> SavingChanges(DbContextEventData e, InterceptionResult<int> r)
    { Mark(e.Context); return base.SavingChanges(e, r); }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData e, InterceptionResult<int> r, CancellationToken ct = default)
    { Mark(e.Context); return base.SavingChangesAsync(e, r, ct); }

    public override int SavedChanges(SaveChangesCompletedEventData e, int result)
    {
        if (Take(e.Context)) _cache.BumpAsync().GetAwaiter().GetResult();
        return base.SavedChanges(e, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData e, int result, CancellationToken ct = default)
    {
        if (Take(e.Context)) await _cache.BumpAsync();
        return await base.SavedChangesAsync(e, result, ct);
    }
}
