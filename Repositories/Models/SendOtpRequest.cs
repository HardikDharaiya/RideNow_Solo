using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class SendOtpRequest
    {
        #region Variable Declaration

        [Required(ErrorMessage = MessageConstants.RequiredEmailAddress)]
        [EmailAddress(ErrorMessage = MessageConstants.FormatEmailAddress)]
        [StringLength(150, MinimumLength = 5, ErrorMessage = MessageConstants.LengthEmailAddress)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string Purpose { get; set; } = "SignUp";

        #endregion
    }
}