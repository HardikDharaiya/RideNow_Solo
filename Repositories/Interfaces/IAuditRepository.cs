using System;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IAuditRepository
    {
        #region Functions

        Task<int> WriteAuditLogAsync(AuditLog auditLog);

        Task<PagedResult<AuditLog>> GetPagedAsync(int page, int pageSize, string? entityName, string? actionFilter);

        #endregion
    }
}