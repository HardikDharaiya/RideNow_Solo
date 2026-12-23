using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface ICategoryRepository
    {
        #region Functions

        Task<List<Category>> GetAllActiveAsync();

        Task<Category?> GetByIdAsync(int categoryId);

        Task<int> CreateAsync(Category category);

        Task<bool> UpdateAsync(Category category);

        Task<bool> DeleteAsync(int categoryId);

        #endregion
    }
}