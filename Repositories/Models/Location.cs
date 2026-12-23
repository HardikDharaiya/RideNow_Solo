using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class Location
    {
        #region Variable Declaration

        [Key]
        public int CLocationId { get; set; }

        [Required]
        [StringLength(100, MinimumLength = 3)]
        public string CLocationName { get; set; } = string.Empty;

        [Required]
        [StringLength(60, MinimumLength = 2)]
        public string CCity { get; set; } = string.Empty;

        [Required]
        [StringLength(250, MinimumLength = 5)]
        public string CAddress { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredPinCode)]
        [RegularExpression(@"^\d{6}$", ErrorMessage = MessageConstants.FormatPinCode)]
        public string CPinCode { get; set; } = string.Empty;

        [Range(-90.0, 90.0)]
        public decimal CLatitude { get; set; }

        [Range(-180.0, 180.0)]
        public decimal CLongitude { get; set; }

        [Required]
        [StringLength(20, MinimumLength = 8)]
        public string CContactPhone { get; set; } = string.Empty;

        public bool CIsActive { get; set; } = true;

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        #endregion
    }
}