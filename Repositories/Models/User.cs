using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;

namespace Repositories.Models
{
    public class User
    {
        #region Variable Declaration

        [Key]
        public int CUserId { get; set; }

        [Required(ErrorMessage = MessageConstants.RequiredFullName)]
        [StringLength(100, MinimumLength = 2, ErrorMessage = MessageConstants.LengthFullName)]
        public string CFullName { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredEmailAddress)]
        [EmailAddress(ErrorMessage = MessageConstants.FormatEmailAddress)]
        [StringLength(150, MinimumLength = 5, ErrorMessage = MessageConstants.LengthEmailAddress)]
        public string CEmail { get; set; } = string.Empty;

        [JsonIgnore]
        public string CPasswordHash { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredMobileNumber)]
        [RegularExpression(@"^[6-9]\d{9}$", ErrorMessage = MessageConstants.FormatMobileNumber)]
        public string CMobile { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string CRole { get; set; } = "Customer";

        public DateTime? CDateOfBirth { get; set; }

        [RegularExpression(@"^[A-Z]{2}[0-9]{2}[0-9]{11}$", ErrorMessage = MessageConstants.FormatDrivingLicense)]
        public string? CDrivingLicenseNumber { get; set; }

        public DateTime? CLicenseExpiry { get; set; }

        [StringLength(300)]
        public string? CAddress { get; set; }

        [StringLength(255)]
        public string? CProfileImage { get; set; }

        public int CFailedLoginAttempts { get; set; }

        public DateTime? CLockoutEnd { get; set; }

        public bool CIsActive { get; set; } = true;

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime CUpdatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        [JsonIgnore]
        public IFormFile? ProfileImageFile { get; set; }

        #endregion
    }
}