namespace NFMS.Web;

// Calls the app's own public /health every 10 minutes so a free host does not put it to sleep.
// Only runs when a public URL is known (RENDER_EXTERNAL_URL on Render, or KeepAlive:Url).
public class KeepAliveService : BackgroundService
{
    private readonly string? _url;
    private readonly ILogger<KeepAliveService> _log;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public KeepAliveService(IConfiguration config, ILogger<KeepAliveService> log)
    {
        _log = log;
        var baseUrl = config["KeepAlive:Url"] ?? Environment.GetEnvironmentVariable("RENDER_EXTERNAL_URL");
        _url = string.IsNullOrWhiteSpace(baseUrl) ? null : baseUrl.TrimEnd('/') + "/health";
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (_url is null) return;

        try { await Task.Delay(TimeSpan.FromMinutes(1), ct); } catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        do
        {
            try
            {
                var r = await Http.GetAsync(_url, ct);
                _log.LogInformation("Keep-alive ping: {Status}", (int)r.StatusCode);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { _log.LogWarning(ex, "Keep-alive ping failed."); }
        }
        while (await Next(timer, ct));
    }

    private static async Task<bool> Next(PeriodicTimer t, CancellationToken ct)
    {
        try { return await t.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
