using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Repositories.Models
{
    public class VehicleImageUploadRequest
    {
        #region Variable Declaration

        public IFormFile? ImageFile { get; set; }

        [StringLength(120)]
        public string? Caption { get; set; }

        [Range(1, 50)]
        public int SortOrder { get; set; } = 2;

        #endregion
    }
}