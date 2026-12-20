using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace NFMS.Web.Auth;

// Remembers, for 30 minutes, which email Google has just verified so the registration form can use it.
// The value is encrypted and signed, so it cannot be edited or forged in the browser.
public class RegistrationTicket
{
    public const string CookieName = "nfms_reg";
    public record Ticket(string Email, string Name);

    private readonly ITimeLimitedDataProtector _protector;

    public RegistrationTicket(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector("NFMS.GoogleRegistration").ToTimeLimitedDataProtector();

    public void Issue(HttpContext ctx, string email, string name)
    {
        var value = _protector.Protect(JsonSerializer.Serialize(new Ticket(email, name)), TimeSpan.FromMinutes(30));
        ctx.Response.Cookies.Append(CookieName, value, new CookieOptions
        {
            HttpOnly = true, Secure = ctx.Request.IsHttps, SameSite = SameSiteMode.Lax,
            MaxAge = TimeSpan.FromMinutes(30), IsEssential = true
        });
    }

    public Ticket? Read(HttpContext ctx)
    {
        if (!ctx.Request.Cookies.TryGetValue(CookieName, out var value) || string.IsNullOrEmpty(value)) return null;
        try { return JsonSerializer.Deserialize<Ticket>(_protector.Unprotect(value)); }
        catch { return null; }
    }

    public void Clear(HttpContext ctx) => ctx.Response.Cookies.Delete(CookieName);
}
