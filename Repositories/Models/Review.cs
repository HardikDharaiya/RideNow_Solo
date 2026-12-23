using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class Review
    {
        #region Variable Declaration

        [Key]
        public int CReviewId { get; set; }

        [Required]
        public int CBookingId { get; set; }

        public int CUserId { get; set; }

        [Required]
        public int CVehicleId { get; set; }

        [Range(1, 5)]
        public int CRating { get; set; } = 5;

        [Required]
        [StringLength(600, MinimumLength = 5)]
        public string CComment { get; set; } = string.Empty;

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? CustomerName { get; set; }

        [NotMapped]
        public string? CustomerProfileImage { get; set; }

        [NotMapped]
        public string? VehicleTitle { get; set; }

        #endregion
    }
}