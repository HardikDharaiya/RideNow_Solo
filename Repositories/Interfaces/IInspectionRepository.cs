using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IInspectionRepository
    {
        #region Functions

        Task<PagedResult<Inspection>> GetPagedAsync(int page, int pageSize, string? inspectionType, string? severityFilter);

        Task<List<Inspection>> GetByBookingIdAsync(int bookingId);

        Task<int> CreateAsync(Inspection inspection);

        #endregion
    }
}