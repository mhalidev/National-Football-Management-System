using System.Globalization;
using NFMS.Application.Features.Public;

namespace NFMS.Web.Components;

public static class PublicQuery
{
    public static PublicFilter ToFilter(string? country, string? team, string? from, string? to, string? page)
    {
        Guid? G(string? s) => Guid.TryParse(s, out var x) ? x : null;
        DateTime? D(string? s, int addDays) =>
            DateTime.TryParse(s, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var x)
                ? DateTime.SpecifyKind(x.Date.AddDays(addDays), DateTimeKind.Utc) : null;
        return new PublicFilter(G(country), G(team), D(from, 0), D(to, 1),
            int.TryParse(page, out var p) && p > 0 ? p : 1);
    }
}
