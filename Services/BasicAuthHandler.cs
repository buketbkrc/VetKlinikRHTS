using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Services
{
    public class BasicAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUserClaimsPrincipalFactory<ApplicationUser> _claimsFactory;

        public BasicAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            UserManager<ApplicationUser> userManager,
            IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory)
            : base(options, logger, encoder)
        {
            _userManager = userManager;
            _claimsFactory = claimsFactory;
        }

        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
                return AuthenticateResult.NoResult();

            if (!AuthenticationHeaderValue.TryParse(headerValues.ToString(), out var authHeader) ||
                !string.Equals(authHeader.Scheme, "Basic", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(authHeader.Parameter))
            {
                return AuthenticateResult.NoResult();
            }

            string decoded;
            try
            {
                decoded = Encoding.UTF8.GetString(Convert.FromBase64String(authHeader.Parameter));
            }
            catch
            {
                return AuthenticateResult.Fail("Geçersiz Basic kimlik bilgisi.");
            }

            int separatorIndex = decoded.IndexOf(':');
            if (separatorIndex <= 0)
                return AuthenticateResult.Fail("Geçersiz Basic kimlik bilgisi formatı.");

            var email = decoded[..separatorIndex];
            var password = decoded[(separatorIndex + 1)..];

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null || !await _userManager.CheckPasswordAsync(user, password))
                return AuthenticateResult.Fail("E-posta veya şifre hatalı.");

            var principal = await _claimsFactory.CreateAsync(user);
            var ticket = new AuthenticationTicket(principal, Scheme.Name);
            return AuthenticateResult.Success(ticket);
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.Headers.WWWAuthenticate = "Basic realm=\"VetKlinikRHTS\"";
            return base.HandleChallengeAsync(properties);
        }
    }
}