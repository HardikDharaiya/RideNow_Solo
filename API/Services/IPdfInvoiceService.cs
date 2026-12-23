using System;
using Repositories.Models;

namespace API.Services
{
    public interface IPdfInvoiceService
    {
        #region Functions

        byte[] GenerateGstInvoicePdf(Payment receipt);

        string BuildInvoiceFileName(Payment receipt);

        #endregion
    }
}