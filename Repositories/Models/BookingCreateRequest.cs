using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class BookingCreateRequest
    {
        #region Variable Declaration

        [Required]
        [Range(1, int.MaxValue)]
        public int VehicleId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int PickupLocationId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int ReturnLocationId { get; set; }

        [Required]
        [StringLength(20)]
        public string RentalType { get; set; } = "Daily";

        [Required]
        public DateTime PickupTimestamp { get; set; }

        [Required]
        public DateTime ReturnTimestamp { get; set; }

        [StringLength(30)]
        public string? PromoCode { get; set; }

        [Range(0.00, 100000.00)]
        public decimal ExtrasAmount { get; set; }

        public string ExtrasJson { get; set; } = "[]";

        #endregion
    }
}