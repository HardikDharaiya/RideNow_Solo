using System;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace API.Services
{
    public class EmailService : IEmailService
    {
        #region Variable Declaration

        private readonly string _smtpHost;
        private readonly int _smtpPort;
        private readonly bool _enableSsl;
        private readonly string _fromName;
        private readonly string _username;
        private readonly string _appPassword;
        private readonly ILogger<EmailService> _logger;

        #endregion

        #region Common

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
        {
            _smtpHost = configuration["Smtp:Host"] ?? "smtp.gmail.com";
            _smtpPort = configuration.GetValue<int>("Smtp:Port", 587);
            _enableSsl = configuration.GetValue<bool>("Smtp:EnableSsl", true);
            _fromName = configuration["Smtp:FromName"] ?? "RideNow Gujarat Fleet Systems";
            _username = configuration["Smtp:Username"] ?? string.Empty;
            _appPassword = configuration["Smtp:AppPassword"] ?? string.Empty;
            _logger = logger;
        }

        #endregion

        #region Functions

        public async Task<bool> SendHtmlEmailAsync(
            string toEmail,
            string subject,
            string htmlBody,
            byte[]? attachmentBytes = null,
            string? attachmentFileName = null,
            string attachmentMediaType = "application/pdf")
        {
            if (string.IsNullOrWhiteSpace(toEmail))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(_username) || string.IsNullOrWhiteSpace(_appPassword))
            {
                _logger.LogInformation("SMTP credentials not configured; logged offline email to {Recipient} | Subject: {Subject}", toEmail, subject);
                return false;
            }

            try
            {
                using var mail = new MailMessage();
                mail.From = new MailAddress(_username, _fromName);
                mail.To.Add(toEmail.Trim());
                mail.Subject = subject;
                mail.Body = htmlBody;
                mail.IsBodyHtml = true;

                MemoryStream? attachmentStream = null;
                if (attachmentBytes != null && attachmentBytes.Length > 0 && !string.IsNullOrWhiteSpace(attachmentFileName))
                {
                    attachmentStream = new MemoryStream(attachmentBytes);
                    var attachment = new Attachment(attachmentStream, attachmentFileName, attachmentMediaType);
                    mail.Attachments.Add(attachment);
                }

                try
                {
                    using var client = new SmtpClient(_smtpHost, _smtpPort);
                    client.EnableSsl = _enableSsl;
                    client.UseDefaultCredentials = false;
                    client.Credentials = new NetworkCredential(_username, _appPassword);
                    client.DeliveryMethod = SmtpDeliveryMethod.Network;
                    client.Timeout = 15000;

                    await client.SendMailAsync(mail);
                    _logger.LogInformation("Gmail SMTP delivered email to {Recipient} | Subject: {Subject}", toEmail, subject);
                    return true;
                }
                finally
                {
                    attachmentStream?.Dispose();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gmail SMTP dispatch fallback triggered for {Recipient} | Subject: {Subject}", toEmail, subject);
                return false;
            }
        }

        public async Task<bool> SendOtpEmailAsync(string toEmail, string otpCode, string purposeLabel)
        {
            var safePurpose = WebUtility.HtmlEncode(purposeLabel);
            var safeOtp = WebUtility.HtmlEncode(otpCode);

            var subject = $"RideNow Verification Code: {otpCode} ({purposeLabel})";
            var innerHtml =
                $"<p style=\"margin:0 0 12px 0;color:#222018;font-size:15px;\">Use the 6-digit verification code below to complete your <strong>{safePurpose}</strong> request on RideNow Gujarat.</p>" +
                $"<div style=\"margin:20px 0;padding:18px;background-color:#E8DEC9;border:2px dashed #D68C2A;border-radius:10px;text-align:center;\">" +
                $"<span style=\"font-family:Consolas,monospace;font-size:32px;font-weight:700;letter-spacing:8px;color:#222018;\">{safeOtp}</span>" +
                $"</div>" +
                $"<p style=\"margin:0;color:#575243;font-size:13px;\">This verification code expires in <strong>5 minutes</strong> and allows up to 3 attempts. If you did not request this code, you can ignore this email.</p>";

            var fullHtml = WrapBrandedTemplate("6-Digit Security Code", safePurpose, innerHtml);
            return await SendHtmlEmailAsync(toEmail, subject, fullHtml);
        }

        public async Task<bool> SendNotificationEmailAsync(
            string toEmail,
            string title,
            string message,
            string eventBadge,
            byte[]? pdfAttachment = null,
            string? pdfFileName = null)
        {
            var safeTitle = WebUtility.HtmlEncode(title);
            var safeMessage = WebUtility.HtmlEncode(message);
            var safeBadge = WebUtility.HtmlEncode(eventBadge);

            var attachmentNote = pdfAttachment != null && !string.IsNullOrWhiteSpace(pdfFileName)
                ? $"<p style=\"margin:14px 0 0 0;padding:10px 14px;background-color:#E8DEC9;border-radius:6px;color:#222018;font-size:13px;\"><strong>Attachment included:</strong> {WebUtility.HtmlEncode(pdfFileName)} (Rule 46 GST Tax Invoice)</p>"
                : string.Empty;

            var innerHtml =
                $"<h2 style=\"margin:0 0 10px 0;color:#222018;font-size:20px;\">{safeTitle}</h2>" +
                $"<p style=\"margin:0;color:#222018;font-size:15px;line-height:1.6;\">{safeMessage}</p>" +
                attachmentNote;

            var fullHtml = WrapBrandedTemplate(safeBadge, "RideNow Fleet Alert", innerHtml);
            return await SendHtmlEmailAsync(toEmail, $"RideNow: {title}", fullHtml, pdfAttachment, pdfFileName, "application/pdf");
        }

        private static string WrapBrandedTemplate(string badgeText, string subtitleText, string bodyContentHtml)
        {
            return
                "<!DOCTYPE html><html lang=\"en\"><body style=\"margin:0;padding:24px;background-color:#F5EFE4;font-family:Segoe UI,Arial,sans-serif;\">" +
                "<div style=\"max-width:600px;margin:0 auto;background-color:#FAF6EE;border:1px solid #D2C6B0;border-radius:12px;overflow:hidden;\">" +
                "<div style=\"background-color:#B94A26;padding:20px 24px;color:#F5EFE4;\">" +
                "<div style=\"display:inline-block;padding:4px 12px;border-radius:999px;background-color:#D68C2A;color:#222018;font-size:12px;font-weight:700;\">" + badgeText + "</div>" +
                "<h1 style=\"margin:10px 0 2px 0;font-size:22px;color:#F5EFE4;\">RideNow Gujarat Fleet Mobility</h1>" +
                "<div style=\"font-size:13px;color:#E8DEC9;\">" + subtitleText + "</div>" +
                "</div>" +
                "<div style=\"padding:24px;\">" + bodyContentHtml + "</div>" +
                "<div style=\"padding:14px 24px;background-color:#E8DEC9;border-top:1px dashed #D2C6B0;font-size:12px;color:#575243;\">" +
                "RideNow Fleet HQ, VIP Road, Vesu, Surat 395007 &bull; GSTIN: 24AAAAA0000A1Z5" +
                "</div></div></body></html>";
        }

        #endregion
    }
}