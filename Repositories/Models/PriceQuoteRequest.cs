using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class PriceQuoteRequest
    {
        #region Variable Declaration

        [Required]
        [Range(1, int.MaxValue)]
        public int VehicleId { get; set; }

        [Required]
        public DateTime PickupTimestamp { get; set; }

        [Required]
        public DateTime ReturnTimestamp { get; set; }

        [Required]
        [StringLength(20)]
        public string RentalType { get; set; } = "Daily";

        [StringLength(30)]
        public string? PromoCode { get; set; }

        [Range(0.00, 100000.00)]
        public decimal ExtrasAmount { get; set; }

        #endregion
    }
}