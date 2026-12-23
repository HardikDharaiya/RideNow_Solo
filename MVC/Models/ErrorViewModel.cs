using System;

namespace MVC.Models
{
    public class ErrorViewModel
    {
        #region Variable Declaration

        public string? RequestId { get; set; }

        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

        #endregion
    }
}