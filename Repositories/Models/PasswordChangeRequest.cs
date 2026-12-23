using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class PasswordChangeRequest
    {
        #region Variable Declaration

        [Required(ErrorMessage = MessageConstants.RequiredPassword)]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredPassword)]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,64}$", ErrorMessage = MessageConstants.FormatPassword)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredPassword)]
        [Compare("NewPassword", ErrorMessage = MessageConstants.PasswordConfirmMismatch)]
        public string ConfirmNewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.OtpFormatRequired)]
        [RegularExpression(@"^\d{6}$", ErrorMessage = MessageConstants.OtpFormatRequired)]
        public string OtpCode { get; set; } = string.Empty;

        #endregion
    }
}