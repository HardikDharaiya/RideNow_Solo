using System;
using Microsoft.AspNetCore.Http;

namespace Repositories.Models
{
    public class ProfilePhotoUploadRequest
    {
        #region Variable Declaration

        public IFormFile? Photo { get; set; }

        #endregion
    }
}