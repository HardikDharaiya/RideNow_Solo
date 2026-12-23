using System;
using Repositories.Models;

namespace API.Services
{
    public interface IJwtTokenService
    {
        #region Functions

        (string Token, DateTime ExpiresAt) GenerateAccessToken(User user);

        (string RawToken, string TokenHash, DateTime ExpiresAt) GenerateRefreshToken();

        string ComputeSha256Hash(string rawToken);

        #endregion
    }
}