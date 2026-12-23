using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class Payment
    {
        #region Variable Declaration

        [Key]
        public int CPaymentId { get; set; }

        [Required]
        public int CBookingId { get; set; }

        [Required]
        [StringLength(80)]
        public string CIdempotencyKey { get; set; } = string.Empty;

        [StringLength(40)]
        public string CInvoiceNumber { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string CGateway { get; set; } = "UPI";

        [StringLength(80)]
        public string CPaymentMethodDetail { get; set; } = string.Empty;

        [StringLength(100)]
        public string CGatewayToken { get; set; } = string.Empty;

        [Range(0.00, 10000000.00)]
        public decimal CAmount { get; set; }

        public decimal CCgstAmount { get; set; }

        public decimal CSgstAmount { get; set; }

        [StringLength(20)]
        public string CStatus { get; set; } = "Completed";

        public DateTime CPaidAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? BookingReference { get; set; }

        [NotMapped]
        public string? CustomerName { get; set; }

        [NotMapped]
        public string? CustomerEmail { get; set; }

        [NotMapped]
        public string? VehicleTitle { get; set; }

        [NotMapped]
        public string? RegistrationNumber { get; set; }

        [NotMapped]
        public string? PickupLocationName { get; set; }

        [NotMapped]
        public string? ReturnLocationName { get; set; }

        [NotMapped]
        public DateTime? PickupTimestamp { get; set; }

        [NotMapped]
        public DateTime? ReturnTimestamp { get; set; }

        [NotMapped]
        public decimal BaseRate { get; set; }

        [NotMapped]
        public decimal ExtrasAmount { get; set; }

        [NotMapped]
        public decimal DiscountAmount { get; set; }

        [NotMapped]
        public decimal DepositAmount { get; set; }

        #endregion
    }
}