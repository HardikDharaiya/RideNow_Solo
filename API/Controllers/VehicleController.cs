using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using API.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class VehicleController : ControllerBase
    {
        #region Variable Declaration

        private readonly IVehicleRepository _vehicleRepository;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;
        private readonly ISearchRepository? _searchRepository;

        #endregion

        #region Common

        public VehicleController(
            IVehicleRepository vehicleRepository,
            IWebHostEnvironment environment,
            IConfiguration configuration,
            ISearchRepository? searchRepository = null)
        {
            _vehicleRepository = vehicleRepository;
            _environment = environment;
            _configuration = configuration;
            _searchRepository = searchRepository;
        }

        #endregion

        #region Events

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? search = null,
            [FromQuery] int? categoryId = null,
            [FromQuery] int? locationId = null,
            [FromQuery] string? status = null,
            [FromQuery] string? sortField = null,
            [FromQuery] string? sortDir = null)
        {
            var pagedResult = await _vehicleRepository.GetPagedAsync(
                page,
                pageSize,
                search,
                categoryId,
                locationId,
                status,
                sortField,
                sortDir);

            return Ok(ApiResponse<PagedResult<Vehicle>>.Ok(pagedResult, MessageConstants.VehicleListLoaded));
        }

        [HttpGet("{id:int}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetById(int id)
        {
            var vehicle = await _vehicleRepository.GetByIdAsync(id);
            if (vehicle == null)
            {
                throw new NotFoundException(MessageConstants.VehicleNotFound);
            }

            return Ok(ApiResponse<Vehicle>.Ok(vehicle, MessageConstants.VehicleDetailsLoaded));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [RequestSizeLimit(5242880)]
        public async Task<IActionResult> Create([FromForm] Vehicle vehicle)
        {
            var normalizedPlate = vehicle.CRegistrationNumber.Trim().ToUpperInvariant();
            if (await _vehicleRepository.ExistsByPlateAsync(normalizedPlate, null))
            {
                return Conflict(ApiResponse<object>.Fail(MessageConstants.DuplicateRegistrationPlate));
            }

            vehicle.CRegistrationNumber = normalizedPlate;
            vehicle.CSpecs = NormalizeJsonOrFallback(vehicle.CSpecs, "{}");
            vehicle.CFeatures = NormalizeJsonOrFallback(vehicle.CFeatures, "[]");

            if (vehicle.PrimaryImageFile != null && vehicle.PrimaryImageFile.Length > 0)
            {
                vehicle.CPrimaryImage = await SaveVerifiedImageFileAsync(vehicle.PrimaryImageFile);
            }
            else if (string.IsNullOrWhiteSpace(vehicle.CPrimaryImage))
            {
                vehicle.CPrimaryImage = "/assets/vehicles/placeholder-car.svg";
            }

            var newVehicleId = await _vehicleRepository.CreateAsync(vehicle);
            await _vehicleRepository.AddGalleryImageAsync(new VehicleImage
            {
                CVehicleId = newVehicleId,
                CImagePath = vehicle.CPrimaryImage,
                CCaption = $"{vehicle.CBrand} {vehicle.CModelName} ({vehicle.CColor}) exterior view",
                CSortOrder = 1
            });

            var savedVehicle = await _vehicleRepository.GetByIdAsync(newVehicleId);
            await SyncSearchIndexSafeAsync(savedVehicle);

            return StatusCode(StatusCodes.Status201Created, ApiResponse<Vehicle>.Ok(savedVehicle, MessageConstants.VehicleSavedSuccess));
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = "Admin")]
        [RequestSizeLimit(5242880)]
        public async Task<IActionResult> Update(int id, [FromForm] Vehicle vehicle)
        {
            var existing = await _vehicleRepository.GetByIdAsync(id);
            if (existing == null)
            {
                throw new NotFoundException(MessageConstants.VehicleNotFound);
            }

            var normalizedPlate = vehicle.CRegistrationNumber.Trim().ToUpperInvariant();
            if (await _vehicleRepository.ExistsByPlateAsync(normalizedPlate, id))
            {
                return Conflict(ApiResponse<object>.Fail(MessageConstants.DuplicateRegistrationPlate));
            }

            vehicle.CVehicleId = id;
            vehicle.CRegistrationNumber = normalizedPlate;
            vehicle.CSpecs = NormalizeJsonOrFallback(vehicle.CSpecs, existing.CSpecs);
            vehicle.CFeatures = NormalizeJsonOrFallback(vehicle.CFeatures, existing.CFeatures);

            if (vehicle.PrimaryImageFile != null && vehicle.PrimaryImageFile.Length > 0)
            {
                vehicle.CPrimaryImage = await SaveVerifiedImageFileAsync(vehicle.PrimaryImageFile);
                await _vehicleRepository.AddGalleryImageAsync(new VehicleImage
                {
                    CVehicleId = id,
                    CImagePath = vehicle.CPrimaryImage,
                    CCaption = $"{vehicle.CBrand} {vehicle.CModelName} ({vehicle.CColor}) updated view",
                    CSortOrder = (existing.GalleryImages?.Count ?? 0) + 1
                });
            }
            else
            {
                vehicle.CPrimaryImage = existing.CPrimaryImage;
            }

            await _vehicleRepository.UpdateAsync(vehicle);
            var updatedVehicle = await _vehicleRepository.GetByIdAsync(id);
            await SyncSearchIndexSafeAsync(updatedVehicle);

            return Ok(ApiResponse<Vehicle>.Ok(updatedVehicle, MessageConstants.VehicleUpdatedSuccess));
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await _vehicleRepository.SoftDeleteAsync(id);
            if (!deleted)
            {
                throw new NotFoundException(MessageConstants.VehicleNotFound);
            }

            if (_searchRepository != null)
            {
                try
                {
                    await _searchRepository.DeleteVehicleFromIndexAsync(id);
                }
                catch
                {
                }
            }

            return Ok(ApiResponse<object>.Ok(null, MessageConstants.VehicleDeletedSuccess));
        }

        [HttpPost("{id:int}/images")]
        [Authorize(Roles = "Admin")]
        [RequestSizeLimit(5242880)]
        public async Task<IActionResult> UploadGalleryImage(int id, [FromForm] VehicleImageUploadRequest request)
        {
            var existing = await _vehicleRepository.GetByIdAsync(id);
            if (existing == null)
            {
                throw new NotFoundException(MessageConstants.VehicleNotFound);
            }

            if (request.ImageFile == null || request.ImageFile.Length == 0)
            {
                return BadRequest(ApiResponse<object>.Fail(MessageConstants.FileUploadMissing));
            }

            var relativePath = await SaveVerifiedImageFileAsync(request.ImageFile);
            var galleryItem = new VehicleImage
            {
                CVehicleId = id,
                CImagePath = relativePath,
                CCaption = string.IsNullOrWhiteSpace(request.Caption) ? $"{existing.CBrand} {existing.CModelName} gallery photo" : request.Caption.Trim(),
                CSortOrder = request.SortOrder < 1 ? 2 : request.SortOrder
            };

            var imageId = await _vehicleRepository.AddGalleryImageAsync(galleryItem);
            galleryItem.CVehicleImageId = imageId;

            return StatusCode(StatusCodes.Status201Created, ApiResponse<VehicleImage>.Ok(galleryItem, MessageConstants.VehicleImageUploadedSuccess));
        }

        #endregion

        #region Functions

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

        private static string NormalizeJsonOrFallback(string? candidateJson, string fallbackJson)
        {
            if (string.IsNullOrWhiteSpace(candidateJson))
            {
                return fallbackJson;
            }

            try
            {
                using var doc = JsonDocument.Parse(candidateJson);
                return doc.RootElement.GetRawText();
            }
            catch
            {
                return fallbackJson;
            }
        }

        private async Task SyncSearchIndexSafeAsync(Vehicle? vehicle)
        {
            if (_searchRepository == null || vehicle == null)
            {
                return;
            }

            try
            {
                await _searchRepository.IndexVehicleAsync(vehicle);
            }
            catch
            {
            }
        }

        #endregion
    }
}