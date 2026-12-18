using System.Collections.Concurrent;
using NFMS.Application.Abstractions;

namespace NFMS.Infrastructure.Services;

// Pushes "new notification" signals to open Blazor circuits (single server instance).
public class NotificationBroadcaster : INotificationBroadcaster
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, Action>> _subs = new();

    public IDisposable Subscribe(string userId, Action onNew)
    {
        var id = Guid.NewGuid();
        _subs.GetOrAdd(userId, _ => new())[id] = onNew;
        return new Sub(() => { if (_subs.TryGetValue(userId, out var d)) d.TryRemove(id, out _); });
    }

    public void Publish(string userId)
    {
        if (!_subs.TryGetValue(userId, out var d)) return;
        foreach (var a in d.Values) { try { a(); } catch { } }
    }

    private sealed class Sub : IDisposable
    {
        private readonly Action _dispose;
        public Sub(Action dispose) => _dispose = dispose;
        public void Dispose() => _dispose();
    }
}
