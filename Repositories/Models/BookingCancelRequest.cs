using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class BookingCancelRequest
    {
        #region Variable Declaration

        [Required]
        [StringLength(250, MinimumLength = 3)]
        public string CancellationReason { get; set; } = string.Empty;

        #endregion
    }
}