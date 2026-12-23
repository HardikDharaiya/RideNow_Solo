using System;

namespace Repositories.Models
{
    public class BusinessRuleException : Exception
    {
        #region Variable Declaration

        public int StatusCode { get; }

        #endregion

        #region Common

        public BusinessRuleException(string message, int statusCode = 400)
            : base(message)
        {
            StatusCode = statusCode;
        }

        public BusinessRuleException(string message, Exception innerException, int statusCode = 400)
            : base(message, innerException)
        {
            StatusCode = statusCode;
        }

        #endregion
    }
}