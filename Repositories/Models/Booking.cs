using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class Booking
    {
        #region Variable Declaration

        [Key]
        public int CBookingId { get; set; }

        [StringLength(30)]
        public string CBookingReference { get; set; } = string.Empty;

        public int CUserId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int CVehicleId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int CPickupLocationId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int CReturnLocationId { get; set; }

        public int? CPromotionId { get; set; }

        [Required]
        [StringLength(20)]
        public string CRentalType { get; set; } = "Daily";

        public DateTime CPickupTimestamp { get; set; }

        public DateTime CReturnTimestamp { get; set; }

        public DateTime CBlockEnd { get; set; }

        public DateTime? CActualReturnTimestamp { get; set; }

        public decimal CBaseRate { get; set; }

        public decimal CExtrasAmount { get; set; }

        public decimal CDiscountAmount { get; set; }

        public decimal CGstAmount { get; set; }

        public decimal CDepositAmount { get; set; }

        public decimal CTotalAmount { get; set; }

        public decimal CCancellationFee { get; set; }

        public decimal CRefundAmount { get; set; }

        public string CExtrasJson { get; set; } = "[]";

        [StringLength(20)]
        public string CStatus { get; set; } = "Pending";

        [StringLength(250)]
        public string? CCancellationReason { get; set; }

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime CUpdatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? CustomerName { get; set; }

        [NotMapped]
        public string? CustomerEmail { get; set; }

        [NotMapped]
        public string? CustomerMobile { get; set; }

        [NotMapped]
        public string? VehicleBrand { get; set; }

        [NotMapped]
        public string? VehicleModelName { get; set; }

        [NotMapped]
        public string? RegistrationNumber { get; set; }

        [NotMapped]
        public string? VehicleImage { get; set; }

        [NotMapped]
        public string? CategoryName { get; set; }

        [NotMapped]
        public string? PickupLocationName { get; set; }

        [NotMapped]
        public string? ReturnLocationName { get; set; }

        [NotMapped]
        public bool HasReview { get; set; }

        #endregion
    }
}