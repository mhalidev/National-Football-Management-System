using NFMS.Domain.Enums;

namespace NFMS.Application.Abstractions;

public enum OtpSendStatus { Sent, Cooldown, TooMany, Failed }
public enum OtpVerifyStatus { Ok, Invalid }

public interface IOtpService
{
    Task<OtpSendStatus> SendAsync(string userId, string email, string fullName, OtpPurpose purpose,
        string? invitation = null, CancellationToken ct = default);

    Task<OtpVerifyStatus> VerifyAsync(string userId, OtpPurpose purpose, string code, CancellationToken ct = default);
}

public interface IMailSender
{
    Task SendAsync(string toEmail, string toName, string subject, string html, string text, CancellationToken ct = default);
}

public interface IEmailPolicy
{
    // Returns an error message, or null when the address looks like a real, mail-capable address.
    Task<string?> ValidateAsync(string email, CancellationToken ct = default);
}
