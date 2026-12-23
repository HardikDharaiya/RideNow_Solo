using System;
using System.Collections.Generic;

namespace Repositories.Models
{
    public class ApiResponse<T>
    {
        #region Variable Declaration

        public bool Success { get; set; }

        public string Message { get; set; } = string.Empty;

        public T? Data { get; set; }

        public List<string> Errors { get; set; } = new List<string>();

        #endregion

        #region Common

        public ApiResponse()
        {
        }

        public ApiResponse(bool success, string message, T? data, List<string>? errors = null)
        {
            Success = success;
            Message = message;
            Data = data;
            if (errors != null)
            {
                Errors = errors;
            }
        }

        #endregion

        #region Functions

        public static ApiResponse<T> Ok(T? data, string message)
        {
            return new ApiResponse<T>(true, message, data, null);
        }

        public static ApiResponse<T> Fail(string message, List<string>? errors = null)
        {
            return new ApiResponse<T>(false, message, default, errors);
        }

        #endregion
    }
}