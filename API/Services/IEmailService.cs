using System;
using System.Threading.Tasks;

namespace API.Services
{
    public interface IEmailService
    {
        #region Functions

        Task<bool> SendHtmlEmailAsync(
            string toEmail,
            string subject,
            string htmlBody,
            byte[]? attachmentBytes = null,
            string? attachmentFileName = null,
            string attachmentMediaType = "application/pdf");

        Task<bool> SendOtpEmailAsync(string toEmail, string otpCode, string purposeLabel);

        Task<bool> SendNotificationEmailAsync(
            string toEmail,
            string title,
            string message,
            string eventBadge,
            byte[]? pdfAttachment = null,
            string? pdfFileName = null);

        #endregion
    }
}