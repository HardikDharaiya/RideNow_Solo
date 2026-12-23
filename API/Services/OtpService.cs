using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Services
{
    public class OtpService : IOtpService
    {
        #region Variable Declaration

        private const int OtpExpiryMinutes = 5;
        private const int VerifiedTicketExpiryMinutes = 10;
        private const int MaxVerificationAttempts = 3;

        private static readonly Regex SixDigitOtpRegex = new Regex(@"^\d{6}$", RegexOptions.Compiled);
        private static readonly ConcurrentDictionary<string, (string OtpHash, int Attempts, DateTime ExpiresAtUtc)> MemoryOtpStore = new ConcurrentDictionary<string, (string OtpHash, int Attempts, DateTime ExpiresAtUtc)>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, DateTime> MemoryVerifiedStore = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        private readonly IEmailService _emailService;
        private readonly ILogger<OtpService> _logger;
        private readonly ICacheRepository? _cacheRepository;

        #endregion

        #region Common

        public OtpService(
            IEmailService emailService,
            ILogger<OtpService> logger,
            ICacheRepository? cacheRepository = null)
        {
            _emailService = emailService;
            _logger = logger;
            _cacheRepository = cacheRepository;
        }

        #endregion

        #region Functions

        public async Task<(bool EmailDelivered, DateTime ExpiresAtUtc)> SendOtpAsync(string email, string purpose)
        {
            var normalizedEmail = NormalizeEmail(email);
            var normalizedPurpose = NormalizePurpose(purpose);
            var otpKey = BuildOtpKey(normalizedPurpose, normalizedEmail);
            var verifiedKey = BuildVerifiedKey(normalizedPurpose, normalizedEmail);

            var otpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
            var otpHash = ComputeSha256Hex(otpCode);
            var expiresAtUtc = DateTime.UtcNow.AddMinutes(OtpExpiryMinutes);
            var ttl = TimeSpan.FromMinutes(OtpExpiryMinutes);

            var payload = new Dictionary<string, string>
            {
                ["hash"] = otpHash,
                ["attempts"] = "0",
                ["expiresAtUtc"] = expiresAtUtc.ToString("O", CultureInfo.InvariantCulture)
            };

            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(verifiedKey);
                await _cacheRepository.SetAsync(otpKey, payload, ttl);
            }

            MemoryVerifiedStore.TryRemove(verifiedKey, out _);
            MemoryOtpStore[otpKey] = (otpHash, 0, expiresAtUtc);
            PruneExpiredMemoryEntries();

            var purposeLabel = ResolvePurposeLabel(normalizedPurpose);
            var delivered = await _emailService.SendOtpEmailAsync(normalizedEmail, otpCode, purposeLabel);

            _logger.LogInformation(
                "Generated 6-digit OTP for {Email} ({Purpose}) | EmailDelivered={Delivered} | ExpiresAtUtc={ExpiresAtUtc}",
                normalizedEmail,
                normalizedPurpose,
                delivered,
                expiresAtUtc);

            return (delivered, expiresAtUtc);
        }

        public async Task<bool> VerifyOtpAsync(
            string email,
            string purpose,
            string otpCode,
            bool createVerifiedTicket = true)
        {
            var normalizedEmail = NormalizeEmail(email);
            var normalizedPurpose = NormalizePurpose(purpose);
            var cleanOtp = (otpCode ?? string.Empty).Trim();

            if (!SixDigitOtpRegex.IsMatch(cleanOtp))
            {
                throw new BusinessRuleException(MessageConstants.OtpFormatRequired, 400);
            }

            var otpKey = BuildOtpKey(normalizedPurpose, normalizedEmail);
            var storedRecord = await LoadOtpRecordAsync(otpKey);

            if (!storedRecord.Found)
            {
                throw new BusinessRuleException(MessageConstants.OtpMismatchOrExpired, 400);
            }

            if (DateTime.UtcNow > storedRecord.ExpiresAtUtc)
            {
                await RemoveOtpRecordAsync(otpKey);
                throw new BusinessRuleException(MessageConstants.OtpMismatchOrExpired, 400);
            }

            if (storedRecord.Attempts >= MaxVerificationAttempts)
            {
                await RemoveOtpRecordAsync(otpKey);
                throw new BusinessRuleException(MessageConstants.OtpMaxAttemptsReached, 429);
            }

            var incomingHash = ComputeSha256Hex(cleanOtp);
            var isMatch = ConstantTimeHexEquals(storedRecord.OtpHash, incomingHash);

            if (!isMatch)
            {
                var updatedAttempts = storedRecord.Attempts + 1;
                if (updatedAttempts >= MaxVerificationAttempts)
                {
                    await RemoveOtpRecordAsync(otpKey);
                    throw new BusinessRuleException(MessageConstants.OtpMaxAttemptsReached, 429);
                }

                await UpdateAttemptsAsync(otpKey, storedRecord.OtpHash, updatedAttempts, storedRecord.ExpiresAtUtc);
                throw new BusinessRuleException(MessageConstants.OtpMismatchOrExpired, 400);
            }

            await RemoveOtpRecordAsync(otpKey);

            if (createVerifiedTicket)
            {
                var verifiedKey = BuildVerifiedKey(normalizedPurpose, normalizedEmail);
                var ticketExpiresUtc = DateTime.UtcNow.AddMinutes(VerifiedTicketExpiryMinutes);
                if (_cacheRepository != null)
                {
                    await _cacheRepository.SetAsync(
                        verifiedKey,
                        ticketExpiresUtc.ToString("O", CultureInfo.InvariantCulture),
                        TimeSpan.FromMinutes(VerifiedTicketExpiryMinutes));
                }

                MemoryVerifiedStore[verifiedKey] = ticketExpiresUtc;
            }

            return true;
        }

        public async Task<bool> ConsumeOtpOrVerifiedTicketAsync(string email, string purpose, string? otpCode)
        {
            var normalizedEmail = NormalizeEmail(email);
            var normalizedPurpose = NormalizePurpose(purpose);
            var verifiedKey = BuildVerifiedKey(normalizedPurpose, normalizedEmail);

            var hasVerifiedTicket = await TryConsumeVerifiedTicketAsync(verifiedKey);
            if (hasVerifiedTicket)
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(otpCode))
            {
                return await VerifyOtpAsync(normalizedEmail, normalizedPurpose, otpCode, false);
            }

            throw new BusinessRuleException(MessageConstants.OtpVerificationRequired, 400);
        }

        public string NormalizePurpose(string? purpose)
        {
            if (string.IsNullOrWhiteSpace(purpose))
            {
                return "signup";
            }

            var cleaned = purpose.Trim().ToLowerInvariant();
            return cleaned switch
            {
                "signup" => "signup",
                "register" => "signup",
                "forgotpassword" => "forgotpassword",
                "resetpassword" => "forgotpassword",
                "changepassword" => "changepassword",
                "bookingconfirm" => "bookingconfirm",
                _ => "signup"
            };
        }

        private async Task<(bool Found, string OtpHash, int Attempts, DateTime ExpiresAtUtc)> LoadOtpRecordAsync(string otpKey)
        {
            if (_cacheRepository != null)
            {
                var redisDict = await _cacheRepository.GetAsync<Dictionary<string, string>>(otpKey);
                if (redisDict != null
                    && redisDict.TryGetValue("hash", out var hashVal)
                    && !string.IsNullOrWhiteSpace(hashVal))
                {
                    var attemptsVal = redisDict.TryGetValue("attempts", out var attStr) && int.TryParse(attStr, out var parsedAtt)
                        ? parsedAtt
                        : 0;
                    var expVal = redisDict.TryGetValue("expiresAtUtc", out var expStr)
                        && DateTime.TryParse(expStr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedExp)
                        ? parsedExp
                        : DateTime.UtcNow.AddMinutes(OtpExpiryMinutes);

                    return (true, hashVal, attemptsVal, expVal);
                }
            }

            if (MemoryOtpStore.TryGetValue(otpKey, out var memRecord))
            {
                return (true, memRecord.OtpHash, memRecord.Attempts, memRecord.ExpiresAtUtc);
            }

            return (false, string.Empty, 0, DateTime.MinValue);
        }

        private async Task UpdateAttemptsAsync(string otpKey, string otpHash, int updatedAttempts, DateTime expiresAtUtc)
        {
            var remaining = expiresAtUtc - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                await RemoveOtpRecordAsync(otpKey);
                return;
            }

            var payload = new Dictionary<string, string>
            {
                ["hash"] = otpHash,
                ["attempts"] = updatedAttempts.ToString(CultureInfo.InvariantCulture),
                ["expiresAtUtc"] = expiresAtUtc.ToString("O", CultureInfo.InvariantCulture)
            };

            if (_cacheRepository != null)
            {
                await _cacheRepository.SetAsync(otpKey, payload, remaining);
            }

            MemoryOtpStore[otpKey] = (otpHash, updatedAttempts, expiresAtUtc);
        }

        private async Task RemoveOtpRecordAsync(string otpKey)
        {
            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(otpKey);
            }

            MemoryOtpStore.TryRemove(otpKey, out _);
        }

        private async Task<bool> TryConsumeVerifiedTicketAsync(string verifiedKey)
        {
            var nowUtc = DateTime.UtcNow;

            if (_cacheRepository != null)
            {
                var redisTicket = await _cacheRepository.GetAsync<string>(verifiedKey);
                if (!string.IsNullOrWhiteSpace(redisTicket)
                    && DateTime.TryParse(redisTicket, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var redisExp)
                    && redisExp >= nowUtc)
                {
                    await _cacheRepository.RemoveAsync(verifiedKey);
                    MemoryVerifiedStore.TryRemove(verifiedKey, out _);
                    return true;
                }
            }

            if (MemoryVerifiedStore.TryRemove(verifiedKey, out var memExp) && memExp >= nowUtc)
            {
                return true;
            }

            return false;
        }

        private static string NormalizeEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                throw new BusinessRuleException(MessageConstants.RequiredEmailAddress, 400);
            }

            return email.Trim().ToLowerInvariant();
        }

        private static string BuildOtpKey(string normalizedPurpose, string normalizedEmail)
        {
            return $"otp:{normalizedPurpose}:{normalizedEmail}";
        }

        private static string BuildVerifiedKey(string normalizedPurpose, string normalizedEmail)
        {
            return $"otp:verified:{normalizedPurpose}:{normalizedEmail}";
        }

        private static string ResolvePurposeLabel(string normalizedPurpose)
        {
            return normalizedPurpose switch
            {
                "forgotpassword" => "Password Reset",
                "changepassword" => "Account Password Change",
                "bookingconfirm" => "Vehicle Booking Confirmation",
                _ => "Driver Account Registration"
            };
        }

        private static string ComputeSha256Hex(string input)
        {
            var bytes = Encoding.UTF8.GetBytes(input);
            var hash = SHA256.HashData(bytes);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static bool ConstantTimeHexEquals(string expectedHex, string actualHex)
        {
            if (string.IsNullOrEmpty(expectedHex) || string.IsNullOrEmpty(actualHex) || expectedHex.Length != actualHex.Length)
            {
                return false;
            }

            try
            {
                var expectedBytes = Convert.FromHexString(expectedHex);
                var actualBytes = Convert.FromHexString(actualHex);
                return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
            }
            catch
            {
                return false;
            }
        }

        private static void PruneExpiredMemoryEntries()
        {
            var nowUtc = DateTime.UtcNow;

            foreach (var entry in MemoryOtpStore)
            {
                if (entry.Value.ExpiresAtUtc < nowUtc)
                {
                    MemoryOtpStore.TryRemove(entry.Key, out _);
                }
            }

            foreach (var entry in MemoryVerifiedStore)
            {
                if (entry.Value < nowUtc)
                {
                    MemoryVerifiedStore.TryRemove(entry.Key, out _);
                }
            }
        }

        #endregion
    }
}