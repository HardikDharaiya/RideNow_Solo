using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class BookingExtendRequest
    {
        #region Variable Declaration

        [Required]
        public DateTime NewReturnTimestamp { get; set; }

        [StringLength(80)]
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

        #endregion
    }
}