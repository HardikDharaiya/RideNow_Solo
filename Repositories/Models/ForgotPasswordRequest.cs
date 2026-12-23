using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class ForgotPasswordRequest
    {
        #region Variable Declaration

        [Required(ErrorMessage = MessageConstants.RequiredEmailAddress)]
        [EmailAddress(ErrorMessage = MessageConstants.FormatEmailAddress)]
        [StringLength(150, MinimumLength = 5, ErrorMessage = MessageConstants.LengthEmailAddress)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "Please enter the 6-digit verification code sent to your Email address.")]
        public string OtpCode { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredPassword)]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,64}$", ErrorMessage = MessageConstants.FormatPassword)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredPassword)]
        [Compare("NewPassword", ErrorMessage = MessageConstants.PasswordConfirmMismatch)]
        public string ConfirmNewPassword { get; set; } = string.Empty;

        #endregion
    }
}