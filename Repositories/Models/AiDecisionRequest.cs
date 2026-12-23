using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class AiDecisionRequest
    {
        #region Variable Declaration

        [Required]
        public bool Accept { get; set; }

        [StringLength(250)]
        public string? AdminNotes { get; set; }

        #endregion
    }
}