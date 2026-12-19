using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using NFMS.Application.Abstractions;

namespace NFMS.Infrastructure.Services;

// Sends through Brevo's HTTPS API (works on free hosts that block SMTP ports).
public class BrevoEmailSender : IMailSender
{
    private readonly HttpClient _http;
    private readonly string _apiKey, _fromEmail, _fromName;

    public BrevoEmailSender(HttpClient http, IConfiguration cfg)
    {
        _http = http;
        _apiKey = cfg["Email:Brevo:ApiKey"] ?? "";
        _fromEmail = cfg["Email:FromEmail"] ?? "";
        _fromName = cfg["Email:FromName"] ?? "NFMS";
    }

    public async Task SendAsync(string toEmail, string toName, string subject, string html, string text, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_fromEmail))
            throw new InvalidOperationException("Email:FromEmail is not configured.");

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        req.Headers.Add("api-key", _apiKey);
        req.Content = JsonContent.Create(new
        {
            sender = new { name = _fromName, email = _fromEmail },
            to = new[] { new { email = toEmail, name = toName } },
            subject,
            htmlContent = html,
            textContent = text
        });

        using var res = await _http.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"Email provider returned {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync(ct)}");
    }
}
