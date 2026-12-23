using System;
using System.Threading.Tasks;

namespace API.Services
{
    public interface IOtpService
    {
        #region Functions

        Task<(bool EmailDelivered, DateTime ExpiresAtUtc)> SendOtpAsync(string email, string purpose);

        Task<bool> VerifyOtpAsync(string email, string purpose, string otpCode, bool createVerifiedTicket = true);

        Task<bool> ConsumeOtpOrVerifiedTicketAsync(string email, string purpose, string? otpCode);

        string NormalizePurpose(string? purpose);

        #endregion
    }
}