using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class Category
    {
        #region Variable Declaration

        [Key]
        public int CCategoryId { get; set; }

        [Required]
        [StringLength(50, MinimumLength = 2)]
        public string CCategoryName { get; set; } = string.Empty;

        [Required]
        [StringLength(300, MinimumLength = 5)]
        public string CDescription { get; set; } = string.Empty;

        [Range(0.00, 100.00)]
        public decimal CDepositPercent { get; set; } = 15.00m;

        public bool CIsActive { get; set; } = true;

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        #endregion
    }
}