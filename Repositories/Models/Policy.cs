using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class Policy
    {
        #region Variable Declaration

        [Key]
        public int CPolicyId { get; set; }

        [Required]
        [StringLength(60, MinimumLength = 3)]
        public string CPolicyKey { get; set; } = string.Empty;

        [Required]
        [StringLength(100, MinimumLength = 1)]
        public string CPolicyValue { get; set; } = string.Empty;

        [Required]
        [StringLength(250, MinimumLength = 5)]
        public string CDescription { get; set; } = string.Empty;

        public DateTime CUpdatedAt { get; set; } = DateTime.UtcNow;

        #endregion
    }
}