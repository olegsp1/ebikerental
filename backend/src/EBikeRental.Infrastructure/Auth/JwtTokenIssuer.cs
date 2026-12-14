using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using EBikeRental.Application.Auth;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using Microsoft.IdentityModel.Tokens;

namespace EBikeRental.Infrastructure.Auth;

public sealed class JwtTokenIssuer : IAuthTokenIssuer
{
    private const string AccessTokenUse = "access";
    private const string PhoneRegistrationTokenUse = "phone_registration";

    private readonly AuthOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly SigningCredentials _signingCredentials;
    private readonly JwtSecurityTokenHandler _handler = new();
    private readonly TokenValidationParameters _registrationTokenValidation;

    public JwtTokenIssuer(AuthOptions options, TimeProvider timeProvider)
    {
        _options = options;
        _timeProvider = timeProvider;

        if (string.IsNullOrWhiteSpace(options.Jwt.SigningKey))
        {
            throw new InvalidOperationException(
                "Auth:Jwt:SigningKey is not configured. " +
                "Set Auth__Jwt__SigningKey or use appsettings.Development.json.");
        }

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Jwt.SigningKey));
        if (signingKey.KeySize < 256)
        {
            throw new InvalidOperationException(
                "Auth:Jwt:SigningKey must be at least 32 bytes (256 bits).");
        }

        _signingCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        _registrationTokenValidation = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = options.Jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = options.Jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = "role"
        };
    }

    public AuthSession IssueCustomerToken(User user)
        => CreateAccessToken(
            user.Id.ToString(),
            "customer",
            user.Phone,
            null,
            $"{user.LastName} {user.FirstName}".Trim());

    public AuthSession IssueAdminToken(AdminAccount admin)
        => CreateAccessToken(
            admin.Id.ToString(),
            "admin",
            null,
            admin.Login,
            admin.Login,
            admin.Role == AdminRole.Admin ? "admin" : "manager");

    public string IssuePhoneRegistrationToken(string phone, DateTimeOffset now)
    {
        var claims = new[]
        {
            new Claim("phone", phone),
            new Claim("token_use", PhoneRegistrationTokenUse),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var token = new JwtSecurityToken(
            issuer: _options.Jwt.Issuer,
            audience: _options.Jwt.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: now.UtcDateTime.AddMinutes(
                Math.Max(1, _options.Jwt.RegistrationTokenMinutes)),
            signingCredentials: _signingCredentials);

        return _handler.WriteToken(token);
    }

    public bool TryReadPhoneRegistrationToken(string token, out string phone)
    {
        phone = string.Empty;

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        try
        {
            var principal = _handler.ValidateToken(
                token,
                _registrationTokenValidation,
                out _);

            if (!string.Equals(
                    principal.FindFirst("token_use")?.Value,
                    PhoneRegistrationTokenUse,
                    StringComparison.Ordinal))
            {
                return false;
            }

            var value = principal.FindFirst("phone")?.Value;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            phone = value;
            return true;
        }
        catch (SecurityTokenException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private AuthSession CreateAccessToken(
        string subject,
        string role,
        string? phone,
        string? login,
        string displayName,
        string? adminRole = null)
    {
        var now = _timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(Math.Max(1, _options.Jwt.AccessTokenMinutes));

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("role", role),
            new("token_use", AccessTokenUse),
            new("display_name", displayName)
        };

        if (!string.IsNullOrWhiteSpace(adminRole))
        {
            claims.Add(new Claim("admin_role", adminRole));
        }

        if (!string.IsNullOrWhiteSpace(phone))
        {
            claims.Add(new Claim("phone", phone));
        }

        if (!string.IsNullOrWhiteSpace(login))
        {
            claims.Add(new Claim("login", login));
        }

        var token = new JwtSecurityToken(
            issuer: _options.Jwt.Issuer,
            audience: _options.Jwt.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: _signingCredentials);

        return new AuthSession(
            _handler.WriteToken(token),
            expiresAt,
            role,
            displayName,
            adminRole);
    }
}
