using Microsoft.Extensions.Logging;
using NFMS.Application.Abstractions;

namespace NFMS.Infrastructure.Services;

// Development fallback when no email provider is configured: the message (and code) is written to the console.
public class LogEmailSender : IMailSender
{
    private readonly ILogger<LogEmailSender> _log;
    public LogEmailSender(ILogger<LogEmailSender> log) => _log = log;

    public Task SendAsync(string toEmail, string toName, string subject, string html, string text, CancellationToken ct = default)
    {
        _log.LogWarning("EMAIL NOT SENT (no provider configured). To: {To} | {Subject}\n{Text}", toEmail, subject, text);
        return Task.CompletedTask;
    }
}
