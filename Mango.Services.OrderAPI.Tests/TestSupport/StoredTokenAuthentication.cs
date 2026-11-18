using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace Mango.Services.OrderAPI.Tests.TestSupport;

internal sealed class StoredTokenAuthentication(string? token) : IAuthenticationService
{
    public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme)
    {
        var properties = new AuthenticationProperties();
        if (token is not null) properties.StoreTokens([new AuthenticationToken { Name = "access_token", Value = token }]);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity("local-token-store")), properties, "local-token-store")));
    }
    public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        => throw new InvalidOperationException("Unexpected challenge");
    public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        => throw new InvalidOperationException("Unexpected forbid");
    public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties)
        => throw new InvalidOperationException("Unexpected sign-in");
    public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        => throw new InvalidOperationException("Unexpected sign-out");
}
