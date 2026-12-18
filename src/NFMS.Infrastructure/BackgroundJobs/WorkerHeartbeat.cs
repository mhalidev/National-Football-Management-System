namespace NFMS.Infrastructure.BackgroundJobs;

public class WorkerHeartbeat
{
    public bool Enabled { get; set; } = true;
    public DateTime StartedAtUtc { get; } = DateTime.UtcNow;
    public DateTime? LastRunUtc { get; set; }
    public string? LastError { get; set; }
}
