using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class LoginRequest
    {
        #region Variable Declaration

        [Required(ErrorMessage = MessageConstants.RequiredEmailAddress)]
        [EmailAddress(ErrorMessage = MessageConstants.FormatEmailAddress)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = MessageConstants.RequiredPassword)]
        public string Password { get; set; } = string.Empty;

        #endregion
    }
}