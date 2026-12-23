using System;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IUserRepository
    {
        #region Functions

        Task<User?> GetByEmailAsync(string email);

        Task<User?> GetByIdAsync(int userId);

        Task<int> CreateUserAsync(User user);

        Task<bool> UpdateProfileAsync(int userId, ProfileUpdateRequest request);

        Task<bool> UpdatePasswordHashAsync(int userId, string newPasswordHash);

        Task<bool> UpdateProfilePhotoAsync(int userId, string fileName);

        Task<int> IncrementFailedLoginAsync(int userId, int maxAttempts, int lockoutMinutes);

        Task ResetFailedLoginAsync(int userId);

        Task SaveRefreshTokenAsync(RefreshToken refreshToken);

        Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash);

        Task RotateRefreshTokenAsync(int oldTokenId, string replacedByHash, RefreshToken newToken);

        Task RevokeAllUserRefreshTokensAsync(int userId);

        Task RevokeRefreshTokenAsync(string tokenHash);

        #endregion
    }
}