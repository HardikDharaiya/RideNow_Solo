using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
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
    [Authorize(Roles = "Admin")]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class InspectionController : ControllerBase
    {
        #region Variable Declaration

        private readonly IInspectionRepository _inspectionRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IVehicleRepository _vehicleRepository;
        private readonly IMaintenanceService _maintenanceService;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;

        #endregion

        #region Common

        public InspectionController(
            IInspectionRepository inspectionRepository,
            IBookingRepository bookingRepository,
            IVehicleRepository vehicleRepository,
            IMaintenanceService maintenanceService,
            IWebHostEnvironment environment,
            IConfiguration configuration)
        {
            _inspectionRepository = inspectionRepository;
            _bookingRepository = bookingRepository;
            _vehicleRepository = vehicleRepository;
            _maintenanceService = maintenanceService;
            _environment = environment;
            _configuration = configuration;
        }

        #endregion

        #region Events

        [HttpGet]
        public async Task<IActionResult> GetPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? inspectionType = null,
            [FromQuery] string? severity = null)
        {
            var paged = await _inspectionRepository.GetPagedAsync(page, pageSize, inspectionType, severity);
            return Ok(ApiResponse<PagedResult<Inspection>>.Ok(paged, MessageConstants.InspectionListLoaded));
        }

        [HttpGet("booking/{bookingId:int}")]
        public async Task<IActionResult> GetByBookingId(int bookingId)
        {
            var list = await _inspectionRepository.GetByBookingIdAsync(bookingId);
            return Ok(ApiResponse<List<Inspection>>.Ok(list, MessageConstants.InspectionListLoaded));
        }

        [HttpPost]
        [RequestSizeLimit(15728640)]
        public async Task<IActionResult> CreateInspection([FromForm] Inspection inspection)
        {
            var adminUserId = GetClaimUserId();
            var booking = await _bookingRepository.GetByIdAsync(inspection.CBookingId, null);
            if (booking == null)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            inspection.CVehicleId = booking.CVehicleId;
            inspection.CInspectedByUserId = adminUserId;
            inspection.CInspectionType = string.Equals(inspection.CInspectionType, "CheckIn", StringComparison.OrdinalIgnoreCase)
                ? "CheckIn"
                : "CheckOut";

            var (normalizedDamageJson, computedRepairTotal, hasSevereDamage, severeSummary) = ParseDamageList(inspection.CDamageList);
            inspection.CDamageList = normalizedDamageJson;
            if (inspection.CEstimatedRepairTotal <= 0m && computedRepairTotal > 0m)
            {
                inspection.CEstimatedRepairTotal = computedRepairTotal;
            }

            var savedPhotoPaths = new List<string>();
            if (inspection.UploadedPhotos != null && inspection.UploadedPhotos.Count > 0)
            {
                foreach (var file in inspection.UploadedPhotos)
                {
                    if (file != null && file.Length > 0)
                    {
                        var relPath = await SaveVerifiedImageFileAsync(file);
                        savedPhotoPaths.Add(relPath);
                    }
                }
            }

            inspection.CPhotoFiles = JsonSerializer.Serialize(savedPhotoPaths);

            var inspectionId = await _inspectionRepository.CreateAsync(inspection);
            inspection.CInspectionId = inspectionId;

            int? autoMaintenanceJobId = null;

            if (inspection.CInspectionType == "CheckIn")
            {
                await _vehicleRepository.UpdateMileageAndFuelAsync(
                    inspection.CVehicleId,
                    inspection.COdometerKm,
                    inspection.CFuelPercent);

                if (hasSevereDamage)
                {
                    var repairJob = new MaintenanceJob
                    {
                        CVehicleId = inspection.CVehicleId,
                        CMaintenancePlanId = null,
                        CJobType = "InspectionRepair",
                        CDescription = $"Auto-scheduled from Check-In Inspection #{inspectionId} ({booking.CBookingReference}): {severeSummary}",
                        CScheduledDate = DateTime.UtcNow.Date,
                        CWorkshopName = "RideNow Surat Body & Collision Bay"
                    };

                    autoMaintenanceJobId = await _maintenanceService.ScheduleJobAsync(repairJob);
                }
            }

            var responseData = new
            {
                inspectionId = inspectionId,
                bookingId = inspection.CBookingId,
                vehicleId = inspection.CVehicleId,
                inspectionType = inspection.CInspectionType,
                estimatedRepairTotal = inspection.CEstimatedRepairTotal,
                photoFiles = savedPhotoPaths,
                autoScheduledMaintenanceJobId = autoMaintenanceJobId
            };

            return StatusCode(StatusCodes.Status201Created, ApiResponse<object>.Ok(responseData, MessageConstants.InspectionSavedSuccess));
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

        private static (string NormalizedJson, decimal RepairTotal, bool HasSevereDamage, string SevereSummary) ParseDamageList(string? rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return ("[]", 0m, false, string.Empty);
            }

            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                if (doc.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return ("[]", 0m, false, string.Empty);
                }

                var repairTotal = 0m;
                var hasSevere = false;
                var severeParts = new List<string>();

                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (item.TryGetProperty("estimatedRepairCost", out var costEl) && costEl.ValueKind == JsonValueKind.Number && costEl.TryGetDecimal(out var costVal))
                    {
                        repairTotal += Math.Max(0m, costVal);
                    }

                    var severity = item.TryGetProperty("severity", out var sevEl) && sevEl.ValueKind == JsonValueKind.String
                        ? sevEl.GetString() ?? string.Empty
                        : string.Empty;

                    var part = item.TryGetProperty("part", out var partEl) && partEl.ValueKind == JsonValueKind.String
                        ? partEl.GetString() ?? "Body Panel"
                        : "Body Panel";

                    if (string.Equals(severity, "Major", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(severity, "Critical", StringComparison.OrdinalIgnoreCase))
                    {
                        hasSevere = true;
                        severeParts.Add($"{part} ({severity})");
                    }
                }

                var summary = severeParts.Count > 0 ? string.Join(", ", severeParts) : "Damage repair required";
                return (doc.RootElement.GetRawText(), repairTotal, hasSevere, summary);
            }
            catch
            {
                return ("[]", 0m, false, string.Empty);
            }
        }

        private async Task<string> SaveVerifiedImageFileAsync(IFormFile file)
        {
            var maxBytes = _configuration.GetValue<long>("FileUpload:MaxFileSizeBytes", 5242880);
            if (file.Length > maxBytes)
            {
                throw new BusinessRuleException(MessageConstants.FileUploadSizeExceeded, 400);
            }

            var allowedExtensions = _configuration.GetSection("FileUpload:AllowedExtensions").Get<string[]>()
                ?? new[] { ".jpg", ".jpeg", ".png", ".webp" };

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? string.Empty;
            if (!allowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
            {
                throw new BusinessRuleException(MessageConstants.FileUploadExtensionNotAllowed, 400);
            }

            await using var memoryStream = new MemoryStream();
            await file.CopyToAsync(memoryStream);
            var bytes = memoryStream.ToArray();

            if (!HasValidImageSignature(bytes, ext))
            {
                throw new BusinessRuleException(MessageConstants.FileUploadSignatureMismatch, 400);
            }

            var webRoot = string.IsNullOrWhiteSpace(_environment.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _environment.WebRootPath;

            var uploadsDir = Path.Combine(webRoot, "uploads");
            Directory.CreateDirectory(uploadsDir);

            var safeFileName = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(uploadsDir, safeFileName);

            await using (var fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await fileStream.WriteAsync(bytes, 0, bytes.Length);
            }

            return $"/uploads/{safeFileName}";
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