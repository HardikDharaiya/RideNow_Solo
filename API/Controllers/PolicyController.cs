using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using API.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class PolicyController : ControllerBase
    {
        #region Variable Declaration

        private const string CacheKeyAllPolicies = "cache:policies:all";

        private readonly IPolicyRepository _policyRepository;
        private readonly ICacheRepository? _cacheRepository;

        #endregion

        #region Common

        public PolicyController(
            IPolicyRepository policyRepository,
            ICacheRepository? cacheRepository = null)
        {
            _policyRepository = policyRepository;
            _cacheRepository = cacheRepository;
        }

        #endregion

        #region Events

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetAll()
        {
            if (_cacheRepository != null)
            {
                var cached = await _cacheRepository.GetAsync<List<Policy>>(CacheKeyAllPolicies);
                if (cached != null && cached.Count > 0)
                {
                    return Ok(ApiResponse<List<Policy>>.Ok(cached, MessageConstants.PolicyListLoaded));
                }
            }

            var policies = await _policyRepository.GetAllPoliciesAsync();

            if (_cacheRepository != null)
            {
                await _cacheRepository.SetAsync(CacheKeyAllPolicies, policies, TimeSpan.FromMinutes(5));
            }

            return Ok(ApiResponse<List<Policy>>.Ok(policies, MessageConstants.PolicyListLoaded));
        }

        [HttpGet("{key}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetByKey(string key)
        {
            var policy = await _policyRepository.GetByKeyAsync(key);
            if (policy == null)
            {
                throw new NotFoundException(MessageConstants.ValidationSummaryError);
            }

            return Ok(ApiResponse<Policy>.Ok(policy, MessageConstants.PolicyListLoaded));
        }

        [HttpPut("{key}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateValue(string key, [FromBody] Policy policyUpdate)
        {
            var updated = await _policyRepository.UpdatePolicyValueAsync(key, policyUpdate.CPolicyValue);
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.ValidationSummaryError);
            }

            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(CacheKeyAllPolicies);
            }

            var refreshed = await _policyRepository.GetByKeyAsync(key);
            return Ok(ApiResponse<Policy>.Ok(refreshed, MessageConstants.PolicyUpdatedSuccess));
        }

        #endregion
    }
}