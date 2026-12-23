using System;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using API.Filters;
using API.Services;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class ProfileController : ControllerBase
    {
        #region Variable Declaration

        private const int BcryptWorkFactor = 12;

        private readonly IUserRepository _userRepository;
        private readonly IOtpService _otpService;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;

        #endregion

        #region Common

        public ProfileController(
            IUserRepository userRepository,
            IOtpService otpService,
            IWebHostEnvironment environment,
            IConfiguration configuration)
        {
            _userRepository = userRepository;
            _otpService = otpService;
            _environment = environment;
            _configuration = configuration;
        }

        #endregion

        #region Events

        [HttpGet]
        public async Task<IActionResult> GetMyProfile()
        {
            var userId = GetClaimUserId();
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException(MessageConstants.UnauthorizedAccess);
            }

            return Ok(ApiResponse<User>.Ok(user, MessageConstants.ProfileLoadedSuccess));
        }

        [HttpPut]
        public async Task<IActionResult> UpdateMyProfile([FromBody] ProfileUpdateRequest request)
        {
            var userId = GetClaimUserId();
            var updated = await _userRepository.UpdateProfileAsync(userId, request);
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.UnauthorizedAccess);
            }

            var refreshedUser = await _userRepository.GetByIdAsync(userId);
            return Ok(ApiResponse<User>.Ok(refreshedUser, MessageConstants.ProfileUpdatedSuccess));
        }

        [HttpPost("send-password-otp")]
        public async Task<IActionResult> SendPasswordChangeOtp()
        {
            var userId = GetClaimUserId();
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException(MessageConstants.UnauthorizedAccess);
            }

            var (emailDelivered, expiresAtUtc) = await _otpService.SendOtpAsync(user.CEmail, "changepassword");
            var payload = new
            {
                email = user.CEmail,
                purpose = "changepassword",
                emailDelivered = emailDelivered,
                expiresAtUtc = expiresAtUtc,
                expiresInSeconds = 300
            };

            return Ok(ApiResponse<object>.Ok(payload, MessageConstants.OtpSentSuccess));
        }

        [HttpPost("password")]
        public async Task<IActionResult> ChangeMyPassword([FromBody] PasswordChangeRequest request)
        {
            var userId = GetClaimUserId();
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException(MessageConstants.UnauthorizedAccess);
            }

            var isCurrentValid = BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.CPasswordHash);
            if (!isCurrentValid)
            {
                return BadRequest(ApiResponse<object>.Fail(MessageConstants.CurrentPasswordIncorrect));
            }

            await _otpService.ConsumeOtpOrVerifiedTicketAsync(user.CEmail, "changepassword", request.OtpCode);

            var newHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword, BcryptWorkFactor);
            await _userRepository.UpdatePasswordHashAsync(userId, newHash);
            await _userRepository.RevokeAllUserRefreshTokensAsync(userId);

            return Ok(ApiResponse<object>.Ok(null, MessageConstants.PasswordUpdatedSuccess));
        }

        [HttpPost("photo")]
        [RequestSizeLimit(5242880)]
        public async Task<IActionResult> UploadProfilePhoto([FromForm] ProfilePhotoUploadRequest request)
        {
            var userId = GetClaimUserId();
            var photo = request?.Photo;

            if (photo == null || photo.Length == 0)
            {
                return BadRequest(ApiResponse<object>.Fail(MessageConstants.FileUploadMissing));
            }

            var maxBytes = _configuration.GetValue<long>("FileUpload:MaxFileSizeBytes", 5242880);
            if (photo.Length > maxBytes)
            {
                return BadRequest(ApiResponse<object>.Fail(MessageConstants.FileUploadSizeExceeded));
            }

            var allowedExtensions = _configuration.GetSection("FileUpload:AllowedExtensions").Get<string[]>()
                ?? new[] { ".jpg", ".jpeg", ".png", ".webp" };

            var ext = Path.GetExtension(photo.FileName)?.ToLowerInvariant() ?? string.Empty;
            if (!allowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
            {
                return BadRequest(ApiResponse<object>.Fail(MessageConstants.FileUploadExtensionNotAllowed));
            }

            await using var memoryStream = new MemoryStream();
            await photo.CopyToAsync(memoryStream);
            var headerBytes = memoryStream.ToArray();

            if (!HasValidImageSignature(headerBytes, ext))
            {
                return BadRequest(ApiResponse<object>.Fail(MessageConstants.FileUploadSignatureMismatch));
            }

            var webRoot = string.IsNullOrWhiteSpace(_environment.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _environment.WebRootPath;

            var uploadsDir = Path.Combine(webRoot, "uploads");
            Directory.CreateDirectory(uploadsDir);

            var safeFileName = $"{Guid.NewGuid():N}{ext}";
            var fullFilePath = Path.Combine(uploadsDir, safeFileName);

            await using (var fileStream = new FileStream(fullFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await fileStream.WriteAsync(headerBytes, 0, headerBytes.Length);
            }

            var relativePath = $"/uploads/{safeFileName}";
            await _userRepository.UpdateProfilePhotoAsync(userId, relativePath);

            return Ok(ApiResponse<object>.Ok(new { profileImage = relativePath }, MessageConstants.ProfilePhotoUpdatedSuccess));
        }

        #endregion

        #region Functions

        private int GetClaimUserId()
        {
            var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(claimValue, out var userId) || userId <= 0)
            {
                throw new UnauthorizedAccessException(MessageConstants.UnauthorizedAccess);
            }

            return userId;
        }

        private static bool HasValidImageSignature(byte[] bytes, string extension)
        {
            if (bytes.Length < 12)
            {
                return false;
            }

            if (extension == ".jpg" || extension == ".jpeg")
            {
                return bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
            }

            if (extension == ".png")
            {
                return bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
                    && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;
            }

            if (extension == ".webp")
            {
                return bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46
                    && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50;
            }

            return false;
        }

        #endregion
    }
}