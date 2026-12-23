using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IPolicyRepository
    {
        #region Functions

        Task<List<Policy>> GetAllPoliciesAsync();

        Task<Policy?> GetByKeyAsync(string policyKey);

        Task<string?> GetValueByKeyAsync(string policyKey);

        Task<bool> UpdatePolicyValueAsync(string policyKey, string policyValue);

        #endregion
    }
}