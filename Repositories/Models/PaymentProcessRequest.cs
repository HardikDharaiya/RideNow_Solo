using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class PaymentProcessRequest
    {
        #region Variable Declaration

        [Required]
        [Range(1, int.MaxValue)]
        public int BookingId { get; set; }

        [Required]
        [StringLength(80, MinimumLength = 6)]
        public string IdempotencyKey { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string Gateway { get; set; } = "UPI";

        [StringLength(80)]
        public string? UpiId { get; set; }

        [StringLength(24)]
        public string? CardNumber { get; set; }

        [StringLength(7)]
        public string? CardExpiry { get; set; }

        [StringLength(4)]
        public string? CardCvv { get; set; }

        [StringLength(100)]
        public string? CardHolderName { get; set; }

        #endregion
    }
}