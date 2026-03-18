using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.IdentityModel.Tokens;

namespace Esop.Api.Infrastructure.Authentication
{
    public class AdminAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public AdminAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            // 检查是否有 X-Admin-User 头
            if (Request.Headers.ContainsKey("X-Admin-User"))
            {
                var adminUser = Request.Headers["X-Admin-User"].ToString();
                
                // 验证 admin user (这里可以根据实际需求进行更复杂的验证)
                if (!string.IsNullOrEmpty(adminUser))
                {
                    var claims = new[] {
                        new Claim(ClaimTypes.Name, adminUser),
                        new Claim(ClaimTypes.Role, "Admin")
                    };
                    var identity = new ClaimsIdentity(claims, Scheme.Name);
                    var principal = new ClaimsPrincipal(identity);
                    var ticket = new AuthenticationTicket(principal, Scheme.Name);

                    return Task.FromResult(AuthenticateResult.Success(ticket));
                }
            }

            return Task.FromResult(AuthenticateResult.Fail("Missing or invalid X-Admin-User header"));
        }
    }
}