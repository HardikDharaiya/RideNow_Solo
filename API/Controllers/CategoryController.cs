using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using API.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class CategoryController : ControllerBase
    {
        #region Variable Declaration

        private const string CacheKeyAllCategories = "cache:categories:all";

        private readonly ICategoryRepository _categoryRepository;
        private readonly ICacheRepository? _cacheRepository;

        #endregion

        #region Common

        public CategoryController(
            ICategoryRepository categoryRepository,
            ICacheRepository? cacheRepository = null)
        {
            _categoryRepository = categoryRepository;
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
                var cached = await _cacheRepository.GetAsync<List<Category>>(CacheKeyAllCategories);
                if (cached != null && cached.Count > 0)
                {
                    return Ok(ApiResponse<List<Category>>.Ok(cached, MessageConstants.CategoryListLoaded));
                }
            }

            var categories = await _categoryRepository.GetAllActiveAsync();

            if (_cacheRepository != null)
            {
                await _cacheRepository.SetAsync(CacheKeyAllCategories, categories, TimeSpan.FromMinutes(5));
            }

            return Ok(ApiResponse<List<Category>>.Ok(categories, MessageConstants.CategoryListLoaded));
        }

        [HttpGet("{id:int}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetById(int id)
        {
            var category = await _categoryRepository.GetByIdAsync(id);
            if (category == null)
            {
                throw new NotFoundException(MessageConstants.CategoryNotFound);
            }

            return Ok(ApiResponse<Category>.Ok(category, MessageConstants.CategoryListLoaded));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create([FromBody] Category category)
        {
            var newId = await _categoryRepository.CreateAsync(category);
            category.CCategoryId = newId;

            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(CacheKeyAllCategories);
            }

            return StatusCode(StatusCodes.Status201Created, ApiResponse<Category>.Ok(category, MessageConstants.CategorySavedSuccess));
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(int id, [FromBody] Category category)
        {
            category.CCategoryId = id;
            var updated = await _categoryRepository.UpdateAsync(category);
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.CategoryNotFound);
            }

            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(CacheKeyAllCategories);
            }

            return Ok(ApiResponse<Category>.Ok(category, MessageConstants.CategoryUpdatedSuccess));
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await _categoryRepository.DeleteAsync(id);
            if (!deleted)
            {
                throw new NotFoundException(MessageConstants.CategoryNotFound);
            }

            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(CacheKeyAllCategories);
            }

            return Ok(ApiResponse<object>.Ok(null, MessageConstants.CategoryDeletedSuccess));
        }

        #endregion
    }
}