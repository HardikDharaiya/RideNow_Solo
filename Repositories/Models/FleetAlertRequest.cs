using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class FleetAlertRequest
    {
        #region Variable Declaration

        [Required]
        [StringLength(30)]
        public string AlertType { get; set; } = "Overspeed";

        #endregion
    }
}