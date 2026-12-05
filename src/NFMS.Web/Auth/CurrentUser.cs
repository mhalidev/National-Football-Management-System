using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using NFMS.Application.Abstractions;
using NFMS.Application.Common;

namespace NFMS.Web.Auth;

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _http;
    private readonly AuthenticationStateProvider _auth;

    public CurrentUser(IHttpContextAccessor http, AuthenticationStateProvider auth)
    {
        _http = http;
        _auth = auth;
    }

    private ClaimsPrincipal? Principal
    {
        get
        {
            var fromHttp = _http.HttpContext?.User;
            if (fromHttp?.Identity?.IsAuthenticated == true) return fromHttp;

            try
            {
                var task = _auth.GetAuthenticationStateAsync();
                if (task.IsCompletedSuccessfully && task.Result.User.Identity?.IsAuthenticated == true)
                    return task.Result.User;
            }
            catch { /* no auth state available, treat as anonymous */ }

            return null;
        }
    }

    public bool IsAuthenticated => Principal is not null;
    public string? UserId => Principal?.GetUserId();
    public Guid? CountryId => Principal?.GetCountryId();
    public Guid? TeamId => Principal?.GetTeamId();
}
