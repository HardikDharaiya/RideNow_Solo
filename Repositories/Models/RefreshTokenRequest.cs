using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class RefreshTokenRequest
    {
        #region Variable Declaration

        [Required]
        public string RefreshToken { get; set; } = string.Empty;

        #endregion
    }
}