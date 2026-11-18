using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Mango.Services.CouponAPI.Tests.TestSupport;

internal static class CouponJwt
{
    private const string Key = "coupon-isolated-tests-signature-key-at-least-32-bytes";
    private const string Issuer = "coupon-local-tests";
    private const string Audience = "coupon-local-api";

    public static Dictionary<string, string?> Settings() => new()
    {
        ["ApiSettings:Secret"] = Key,
        ["ApiSettings:Issuer"] = Issuer,
        ["ApiSettings:Audience"] = Audience
    };

    public static string? Create(string kind = "admin")
    {
        if (kind == "absent") return null;
        var now = DateTime.UtcNow;
        var signingKey = kind == "signature" ? "coupon-invalid-signature-key-at-least-32-bytes" : Key;
        var token = new JwtSecurityToken(kind == "issuer" ? "wrong-issuer" : Issuer,
            kind == "audience" ? "wrong-audience" : Audience,
            [new Claim("sub", "local-user"), new Claim("role", kind == "reader" ? "CUSTOMER" : "ADMIN")],
            now.AddHours(-1), kind == "expired" ? now.AddMinutes(-15) : now.AddMinutes(30),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
