using System;

namespace Repositories.Models
{
    public class NotFoundException : Exception
    {
        #region Common

        public NotFoundException(string message)
            : base(message)
        {
        }

        public NotFoundException(string message, Exception innerException)
            : base(message, innerException)
        {
        }

        #endregion
    }
}