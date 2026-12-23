using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class MaintenanceCompleteRequest
    {
        #region Variable Declaration

        [Range(0.00, 1000000.00)]
        public decimal ActualCost { get; set; }

        [Range(0, 1000000)]
        public int OdometerAtService { get; set; }

        #endregion
    }
}