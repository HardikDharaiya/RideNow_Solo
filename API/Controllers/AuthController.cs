using System;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using API.Services;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [EnableRateLimiting("AuthPolicy")]
    public class AuthController : ControllerBase
    {
        #region Variable Declaration

        private const int MaxFailedAttempts = 5;
        private const int LockoutDurationMinutes = 15;
        private const int BcryptWorkFactor = 12;

        private readonly IUserRepository _userRepository;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly IAuditRepository _auditRepository;
        private readonly IOtpService _otpService;
        private readonly IMessageQueueRepository? _messageQueueRepository;

        #endregion

        #region Common

        public AuthController(
            IUserRepository userRepository,
            IJwtTokenService jwtTokenService,
            IAuditRepository auditRepository,
            IOtpService otpService,
            IMessageQueueRepository? messageQueueRepository = null)
        {
            _userRepository = userRepository;
            _jwtTokenService = jwtTokenService;
            _auditRepository = auditRepository;
            _otpService = otpService;
            _messageQueueRepository = messageQueueRepository;
        }

        #endregion

        #region Events

        [HttpPost("send-otp")]
        [AllowAnonymous]
        public async Task<IActionResult> SendOtp([FromBody] SendOtpRequest request)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            var purpose = _otpService.NormalizePurpose(request.Purpose);
            var existingUser = await _userRepository.GetByEmailAsync(normalizedEmail);

            if (purpose == "signup")
            {
                if (existingUser != null)
                {
                    return Conflict(ApiResponse<object>.Fail(MessageConstants.DuplicateEmailAddress));
                }
            }
            else
            {
                if (existingUser == null || !existingUser.CIsActive)
                {
                    return NotFound(ApiResponse<object>.Fail(MessageConstants.ForgotPasswordAccountNotFound));
                }
            }

            var (emailDelivered, expiresAtUtc) = await _otpService.SendOtpAsync(normalizedEmail, purpose);
            await WriteAuthAuditAsync(
                existingUser?.CUserId,
                "AUTH_OTP_SENT",
                JsonSerializer.Serialize(new { email = normalizedEmail, purpose = purpose, emailDelivered = emailDelivered }));

            var payload = new
            {
                email = normalizedEmail,
                purpose = purpose,
                emailDelivered = emailDelivered,
                expiresAtUtc = expiresAtUtc,
                expiresInSeconds = 300
            };

            return Ok(ApiResponse<object>.Ok(payload, MessageConstants.OtpSentSuccess));
        }

        [HttpPost("verify-otp")]
        [AllowAnonymous]
        public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            var purpose = _otpService.NormalizePurpose(request.Purpose);

            await _otpService.VerifyOtpAsync(normalizedEmail, purpose, request.OtpCode, true);

            var existingUser = await _userRepository.GetByEmailAsync(normalizedEmail);
            await WriteAuthAuditAsync(
                existingUser?.CUserId,
                "AUTH_OTP_VERIFIED",
                JsonSerializer.Serialize(new { email = normalizedEmail, purpose = purpose }));

            var payload = new
            {
                email = normalizedEmail,
                purpose = purpose,
                verified = true
            };

            return Ok(ApiResponse<object>.Ok(payload, MessageConstants.OtpVerifiedSuccess));
        }

        [HttpPost("forgot-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            var user = await _userRepository.GetByEmailAsync(normalizedEmail);
            if (user == null || !user.CIsActive)
            {
                return NotFound(ApiResponse<object>.Fail(MessageConstants.ForgotPasswordAccountNotFound));
            }

            await _otpService.ConsumeOtpOrVerifiedTicketAsync(normalizedEmail, "forgotpassword", request.OtpCode);

            var newHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword, BcryptWorkFactor);
            await _userRepository.UpdatePasswordHashAsync(user.CUserId, newHash);
            await _userRepository.RevokeAllUserRefreshTokensAsync(user.CUserId);
            await _userRepository.ResetFailedLoginAsync(user.CUserId);
            await WriteAuthAuditAsync(user.CUserId, "AUTH_FORGOT_PASSWORD_RESET", JsonSerializer.Serialize(new { email = normalizedEmail }));

            return Ok(ApiResponse<object>.Ok(null, MessageConstants.PasswordResetSuccess));
        }

        [HttpPost("register")]
        [AllowAnonymous]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            var existingUser = await _userRepository.GetByEmailAsync(normalizedEmail);
            if (existingUser != null)
            {
                return Conflict(ApiResponse<object>.Fail(MessageConstants.DuplicateEmailAddress));
            }

            await _otpService.ConsumeOtpOrVerifiedTicketAsync(normalizedEmail, "signup", request.OtpCode);

            var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password, BcryptWorkFactor);

            var newUser = new User
            {
                CFullName = request.FullName.Trim(),
                CEmail = normalizedEmail,
                CPasswordHash = passwordHash,
                CMobile = request.Mobile.Trim(),
                CRole = "Customer",
                CDateOfBirth = request.DateOfBirth,
                CDrivingLicenseNumber = string.IsNullOrWhiteSpace(request.DrivingLicenseNumber) ? null : request.DrivingLicenseNumber.Trim().ToUpperInvariant(),
                CLicenseExpiry = request.LicenseExpiry,
                CAddress = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
                CIsActive = true
            };

            var userId = await _userRepository.CreateUserAsync(newUser);
            newUser.CUserId = userId;

            var authPayload = await IssueTokensAndAuditAsync(newUser, "AUTH_REGISTER_SUCCESS");
            return StatusCode(StatusCodes.Status201Created, ApiResponse<AuthResponse>.Ok(authPayload, MessageConstants.RegisterSuccess));
        }

        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            var user = await _userRepository.GetByEmailAsync(request.Email);
            if (user == null)
            {
                await WriteAuthAuditAsync(null, "AUTH_LOGIN_UNKNOWN_EMAIL", JsonSerializer.Serialize(new { email = request.Email }));
                return Unauthorized(ApiResponse<object>.Fail(MessageConstants.LoginCredentialsMismatch));
            }

            if (!user.CIsActive)
            {
                await WriteAuthAuditAsync(user.CUserId, "AUTH_LOGIN_INACTIVE_ACCOUNT", null);
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(MessageConstants.AccountInactive));
            }

            if (user.CLockoutEnd.HasValue && user.CLockoutEnd.Value > DateTime.UtcNow)
            {
                await WriteAuthAuditAsync(user.CUserId, "AUTH_LOGIN_LOCKED_OUT", null);
                return StatusCode(StatusCodes.Status423Locked, ApiResponse<object>.Fail(MessageConstants.AccountLockedOut));
            }

            var isPasswordValid = BCrypt.Net.BCrypt.Verify(request.Password, user.CPasswordHash);
            if (!isPasswordValid)
            {
                var attempts = await _userRepository.IncrementFailedLoginAsync(user.CUserId, MaxFailedAttempts, LockoutDurationMinutes);
                await WriteAuthAuditAsync(user.CUserId, "AUTH_LOGIN_CREDENTIAL_MISMATCH", JsonSerializer.Serialize(new { failedAttempts = attempts }));

                if (attempts >= MaxFailedAttempts)
                {
                    await PublishSecurityAlertIfAvailableAsync(user, attempts);
                    return StatusCode(StatusCodes.Status423Locked, ApiResponse<object>.Fail(MessageConstants.AccountLockedOut));
                }

                return Unauthorized(ApiResponse<object>.Fail(MessageConstants.LoginCredentialsMismatch));
            }

            if (user.CFailedLoginAttempts > 0 || user.CLockoutEnd.HasValue)
            {
                await _userRepository.ResetFailedLoginAsync(user.CUserId);
            }

            var authPayload = await IssueTokensAndAuditAsync(user, "AUTH_LOGIN_SUCCESS");
            return Ok(ApiResponse<AuthResponse>.Ok(authPayload, MessageConstants.LoginSuccess));
        }

        [HttpPost("refresh")]
        [AllowAnonymous]
        public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request)
        {
            var incomingHash = _jwtTokenService.ComputeSha256Hash(request.RefreshToken);
            var storedToken = await _userRepository.GetRefreshTokenByHashAsync(incomingHash);

            if (storedToken == null)
            {
                return Unauthorized(ApiResponse<object>.Fail(MessageConstants.TokenRefreshRejected));
            }

            if (storedToken.CRevokedAt.HasValue)
            {
                await _userRepository.RevokeAllUserRefreshTokensAsync(storedToken.CUserId);
                await WriteAuthAuditAsync(storedToken.CUserId, "AUTH_REFRESH_TOKEN_REUSE_DETECTED", JsonSerializer.Serialize(new { tokenId = storedToken.CRefreshTokenId }));
                return Unauthorized(ApiResponse<object>.Fail(MessageConstants.TokenRefreshRejected));
            }

            if (DateTime.UtcNow >= storedToken.CExpiresAt)
            {
                await _userRepository.RevokeRefreshTokenAsync(incomingHash);
                return Unauthorized(ApiResponse<object>.Fail(MessageConstants.TokenRefreshRejected));
            }

            var user = await _userRepository.GetByIdAsync(storedToken.CUserId);
            if (user == null || !user.CIsActive)
            {
                return Unauthorized(ApiResponse<object>.Fail(MessageConstants.TokenRefreshRejected));
            }

            var (newAccessToken, accessExpiresAt) = _jwtTokenService.GenerateAccessToken(user);
            var (newRawRefresh, newRefreshHash, refreshExpiresAt) = _jwtTokenService.GenerateRefreshToken();

            var newTokenEntity = new RefreshToken
            {
                CUserId = user.CUserId,
                CTokenHash = newRefreshHash,
                CExpiresAt = refreshExpiresAt,
                CCreatedByIp = HttpContext.Connection.RemoteIpAddress?.ToString()
            };

            await _userRepository.RotateRefreshTokenAsync(storedToken.CRefreshTokenId, newRefreshHash, newTokenEntity);
            await WriteAuthAuditAsync(user.CUserId, "AUTH_REFRESH_ROTATED", null);

            var payload = new AuthResponse
            {
                AccessToken = newAccessToken,
                AccessTokenExpiresAt = accessExpiresAt,
                RefreshToken = newRawRefresh,
                RefreshTokenExpiresAt = refreshExpiresAt,
                UserId = user.CUserId,
                FullName = user.CFullName,
                Email = user.CEmail,
                Role = user.CRole,
                ProfileImage = user.CProfileImage
            };

            return Ok(ApiResponse<AuthResponse>.Ok(payload, MessageConstants.TokenRefreshSuccess));
        }

        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                var tokenHash = _jwtTokenService.ComputeSha256Hash(request.RefreshToken);
                await _userRepository.RevokeRefreshTokenAsync(tokenHash);
            }

            return Ok(ApiResponse<object>.Ok(null, MessageConstants.LogoutSuccess));
        }

        #endregion

        #region Functions

        private async Task<AuthResponse> IssueTokensAndAuditAsync(User user, string auditAction)
        {
            var (accessToken, accessExpiresAt) = _jwtTokenService.GenerateAccessToken(user);
            var (rawRefresh, refreshHash, refreshExpiresAt) = _jwtTokenService.GenerateRefreshToken();

            var refreshEntity = new RefreshToken
            {
                CUserId = user.CUserId,
                CTokenHash = refreshHash,
                CExpiresAt = refreshExpiresAt,
                CCreatedByIp = HttpContext.Connection.RemoteIpAddress?.ToString()
            };

            await _userRepository.SaveRefreshTokenAsync(refreshEntity);
            await WriteAuthAuditAsync(user.CUserId, auditAction, JsonSerializer.Serialize(new { role = user.CRole }));

            return new AuthResponse
            {
                AccessToken = accessToken,
                AccessTokenExpiresAt = accessExpiresAt,
                RefreshToken = rawRefresh,
                RefreshTokenExpiresAt = refreshExpiresAt,
                UserId = user.CUserId,
                FullName = user.CFullName,
                Email = user.CEmail,
                Role = user.CRole,
                ProfileImage = user.CProfileImage
            };
        }

        private async Task WriteAuthAuditAsync(int? userId, string action, string? detailsJson)
        {
            var correlationId = HttpContext.Items.ContainsKey("CorrelationId")
                ? HttpContext.Items["CorrelationId"]?.ToString()
                : HttpContext.TraceIdentifier;

            var entry = new AuditLog
            {
                CUserId = userId,
                CAction = action,
                CEntityName = "t_user",
                CEntityId = userId?.ToString(),
                COldValues = null,
                CNewValues = detailsJson,
                CIpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                CCorrelationId = correlationId
            };

            await _auditRepository.WriteAuditLogAsync(entry);
        }

        private async Task PublishSecurityAlertIfAvailableAsync(User user, int failedAttempts)
        {
            if (_messageQueueRepository == null)
            {
                return;
            }

            try
            {
                await _messageQueueRepository.PublishEventAsync("security.alert", new
                {
                    userId = user.CUserId,
                    email = user.CEmail,
                    failedAttempts = failedAttempts,
                    ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    occurredAtUtc = DateTime.UtcNow
                });
            }
            catch
            {
            }
        }

        #endregion
    }
}