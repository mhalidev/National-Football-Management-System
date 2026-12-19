using System.Net.Mail;
using DnsClient;
using DnsClient.Protocol;
using NFMS.Application.Abstractions;

namespace NFMS.Infrastructure.Services;

public class EmailPolicy : IEmailPolicy
{
    private static readonly HashSet<string> Disposable = new(StringComparer.OrdinalIgnoreCase)
    {
        "mailinator.com", "guerrillamail.com", "guerrillamail.net", "guerrillamail.org", "sharklasers.com",
        "10minutemail.com", "10minutemail.net", "tempmail.com", "temp-mail.org", "temp-mail.io",
        "yopmail.com", "yopmail.net", "trashmail.com", "trashmail.net", "getnada.com", "nada.email",
        "throwawaymail.com", "maildrop.cc", "dispostable.com", "fakeinbox.com", "mintemail.com",
        "mohmal.com", "emailondeck.com", "mailnesia.com", "tempail.com", "burnermail.io",
        "mytemp.email", "tempmailo.com", "moakt.com", "spamgourmet.com", "inboxkitten.com",
        "mailcatch.com", "fakemail.net", "discard.email", "tmpmail.org", "tmpmail.net"
    };

    private static readonly LookupClient Dns = new(new LookupClientOptions { Timeout = TimeSpan.FromSeconds(3), Retries = 1 });

    public async Task<string?> ValidateAsync(string email, CancellationToken ct = default)
    {
        email = (email ?? "").Trim();
        const string invalid = "Enter a valid email address.";

        if (email.Length is 0 or > 254 || !MailAddress.TryCreate(email, out var addr) || addr.Address != email)
            return invalid;

        var domain = addr.Host.ToLowerInvariant();
        if (!domain.Contains('.')) return invalid;
        if (Disposable.Contains(domain))
            return "Disposable email addresses are not accepted. Use your real email address.";

        try
        {
            var mx = await Dns.QueryAsync(domain, QueryType.MX, cancellationToken: ct);
            if (mx.Header.ResponseCode == DnsHeaderResponseCode.NotExistentDomain)
                return "That email domain does not exist. Check the spelling.";
            if (mx.Answers.OfType<MxRecord>().Any()) return null;

            var a = await Dns.QueryAsync(domain, QueryType.A, cancellationToken: ct);
            if (a.Answers.OfType<ARecord>().Any()) return null;   // no MX: mail goes to the A record
            return "That email domain cannot receive mail.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;   // DNS unavailable: do not block real users
        }
    }
}
