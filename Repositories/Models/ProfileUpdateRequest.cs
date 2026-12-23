using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class ProfileUpdateRequest
    {
        #region Variable Declaration

        [Required(ErrorMessage = MessageConstants.RequiredFullName)]
        [StringLength(100, MinimumLength = 2, ErrorMessage = MessageConstants.LengthFullName)]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredMobileNumber)]
        [RegularExpression(@"^[6-9]\d{9}$", ErrorMessage = MessageConstants.FormatMobileNumber)]
        public string Mobile { get; set; } = string.Empty;

        public DateTime? DateOfBirth { get; set; }

        [RegularExpression(@"^[A-Z]{2}[0-9]{2}[0-9]{11}$", ErrorMessage = MessageConstants.FormatDrivingLicense)]
        public string? DrivingLicenseNumber { get; set; }

        public DateTime? LicenseExpiry { get; set; }

        [StringLength(300)]
        public string? Address { get; set; }

        #endregion
    }
}