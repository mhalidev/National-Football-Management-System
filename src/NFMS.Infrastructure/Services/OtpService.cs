using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NFMS.Application.Abstractions;
using NFMS.Domain.Entities;
using NFMS.Domain.Enums;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Services;

public class OtpService : IOtpService
{
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);
    private const int MaxPerHour = 5;
    private const int MaxAttempts = 5;

    private readonly NfmsDbContext _db;
    private readonly IMailSender _mail;
    private readonly ILogger<OtpService> _log;
    private readonly byte[] _key;
    private readonly string _baseUrl;

    public OtpService(NfmsDbContext db, IMailSender mail, IConfiguration cfg, ILogger<OtpService> log)
    {
        _db = db; _mail = mail; _log = log;
        var secret = cfg["Otp:Secret"] ?? cfg.GetConnectionString("DefaultConnection") ?? "nfms-otp";
        _key = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        _baseUrl = (cfg["App:BaseUrl"] ?? Environment.GetEnvironmentVariable("RENDER_EXTERNAL_URL") ?? "http://localhost:5178").TrimEnd('/');
    }

    private string Hash(string userId, OtpPurpose purpose, string code) =>
        Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{userId}|{(int)purpose}|{code}")));

    public async Task<OtpSendStatus> SendAsync(string userId, string email, string fullName, OtpPurpose purpose,
        string? invitation = null, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var recent = await _db.OtpCodes
            .Where(o => o.UserId == userId && o.Purpose == purpose && o.CreatedAtUtc > now.AddHours(-1))
            .OrderByDescending(o => o.CreatedAtUtc).ToListAsync(ct);
        if (recent.Count >= MaxPerHour) return OtpSendStatus.TooMany;
        if (recent.Count > 0 && now - recent[0].CreatedAtUtc < Cooldown) return OtpSendStatus.Cooldown;

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var ttl = invitation is null ? TimeSpan.FromMinutes(10) : TimeSpan.FromHours(48);

        // Only the newest code is valid.
        foreach (var old in await _db.OtpCodes
            .Where(o => o.UserId == userId && o.Purpose == purpose && o.ConsumedAtUtc == null).ToListAsync(ct))
            old.ConsumedAtUtc = now;

        var row = new OtpCode
        {
            UserId = userId, Purpose = purpose, CodeHash = Hash(userId, purpose, code), ExpiresAtUtc = now.Add(ttl)
        };
        _db.OtpCodes.Add(row);
        await _db.SaveChangesAsync(ct);

        try
        {
            var (subject, html, text) = Compose(fullName, code, purpose, invitation, ttl);
            await _mail.SendAsync(email, fullName, subject, html, text, ct);
            return OtpSendStatus.Sent;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogError(ex, "Could not send a verification email to {Email}.", email);
            row.ConsumedAtUtc = now;
            await _db.SaveChangesAsync(ct);
            return OtpSendStatus.Failed;
        }
    }

    public async Task<OtpVerifyStatus> VerifyAsync(string userId, OtpPurpose purpose, string code, CancellationToken ct = default)
    {
        code = (code ?? "").Trim();
        if (code.Length != 6 || !code.All(char.IsDigit)) return OtpVerifyStatus.Invalid;

        var now = DateTime.UtcNow;
        var otp = await _db.OtpCodes
            .Where(o => o.UserId == userId && o.Purpose == purpose && o.ConsumedAtUtc == null && o.ExpiresAtUtc > now)
            .OrderByDescending(o => o.CreatedAtUtc).FirstOrDefaultAsync(ct);
        if (otp is null || otp.Attempts >= MaxAttempts) return OtpVerifyStatus.Invalid;

        otp.Attempts++;
        var ok = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Hash(userId, purpose, code)), Encoding.UTF8.GetBytes(otp.CodeHash));
        if (ok) otp.ConsumedAtUtc = now;

        await _db.SaveChangesAsync(ct);
        return ok ? OtpVerifyStatus.Ok : OtpVerifyStatus.Invalid;
    }

    private (string Subject, string Html, string Text) Compose(string fullName, string code, OtpPurpose purpose,
        string? invitation, TimeSpan ttl)
    {
        var who = string.IsNullOrWhiteSpace(fullName) ? "there" : fullName;
        var expiry = ttl.TotalHours >= 1 ? $"{(int)ttl.TotalHours} hours" : $"{(int)ttl.TotalMinutes} minutes";

        string subject, intro;
        if (invitation is not null)
        {
            subject = "You've been added to NFMS";
            intro = $"You've been added to {invitation}. Use this code to activate your account and choose a password:";
        }
        else if (purpose == OtpPurpose.SetPassword)
        {
            subject = "Your NFMS password code";
            intro = "Use this code to choose a new password:";
        }
        else
        {
            subject = "Verify your NFMS email";
            intro = "Use this code to verify your email address:";
        }

        var link = $"{_baseUrl}/{(purpose == OtpPurpose.SetPassword ? "activate" : "verify-email")}";

        var html =
            "<div style=\"font-family:Arial,sans-serif;max-width:480px;color:#17201b\">" +
            $"<p>Hello {WebUtility.HtmlEncode(who)},</p>" +
            $"<p>{WebUtility.HtmlEncode(intro)}</p>" +
            $"<p style=\"font-size:32px;letter-spacing:6px;font-weight:bold;margin:16px 0\">{code}</p>" +
            $"<p>The code expires in {expiry}. If you did not expect this email, you can ignore it.</p>" +
            $"<p><a href=\"{link}\">Open the page to enter your code</a></p></div>";

        var text = $"Hello {who},\n\n{intro}\n\n{code}\n\nThe code expires in {expiry}. If you did not expect this email, ignore it.\n{link}";
        return (subject, html, text);
    }
}
