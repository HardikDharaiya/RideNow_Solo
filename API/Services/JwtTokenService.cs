using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Repositories.Models;

namespace API.Services
{
    public class JwtTokenService : IJwtTokenService
    {
        #region Variable Declaration

        private readonly IConfiguration _configuration;

        #endregion

        #region Common

        public JwtTokenService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        #endregion

        #region Functions

        public (string Token, DateTime ExpiresAt) GenerateAccessToken(User user)
        {
            var jwtKey = _configuration["Jwt:Key"] ?? string.Empty;
            var issuer = _configuration["Jwt:Issuer"] ?? "https://localhost:7101";
            var audience = _configuration["Jwt:Audience"] ?? "https://localhost:7201";
            var accessMinutes = int.TryParse(_configuration["Jwt:AccessTokenExpirationMinutes"], out var parsedMins) ? parsedMins : 15;

            var expiresAt = DateTime.UtcNow.AddMinutes(accessMinutes);
            var keyBytes = Encoding.UTF8.GetBytes(jwtKey);
            var securityKey = new SymmetricSecurityKey(keyBytes);
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.CUserId.ToString()),
                new Claim(ClaimTypes.Email, user.CEmail),
                new Claim(ClaimTypes.Name, user.CFullName),
                new Claim(ClaimTypes.Role, user.CRole),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
            };

            var tokenDescriptor = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                notBefore: DateTime.UtcNow,
                expires: expiresAt,
                signingCredentials: credentials);

            var tokenString = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
            return (tokenString, expiresAt);
        }

        public (string RawToken, string TokenHash, DateTime ExpiresAt) GenerateRefreshToken()
        {
            var refreshDays = int.TryParse(_configuration["Jwt:RefreshTokenExpirationDays"], out var parsedDays) ? parsedDays : 7;
            var randomBytes = RandomNumberGenerator.GetBytes(64);
            var rawToken = Convert.ToBase64String(randomBytes);
            var tokenHash = ComputeSha256Hash(rawToken);
            var expiresAt = DateTime.UtcNow.AddDays(refreshDays);

            return (rawToken, tokenHash, expiresAt);
        }

        public string ComputeSha256Hash(string rawToken)
        {
            var bytes = Encoding.UTF8.GetBytes(rawToken);
            var hashBytes = SHA256.HashData(bytes);
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }

        #endregion
    }
}