using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Repositories.Models;

namespace API.Filters
{
    public class ValidateModelFilter : IActionFilter
    {
        #region Events

        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.ModelState.IsValid)
            {
                return;
            }

            var errors = new List<string>();
            foreach (var state in context.ModelState.Values)
            {
                foreach (var error in state.Errors)
                {
                    if (!string.IsNullOrWhiteSpace(error.ErrorMessage))
                    {
                        errors.Add(error.ErrorMessage);
                    }
                }
            }

            var primaryMessage = errors.FirstOrDefault() ?? MessageConstants.ValidationSummaryError;
            var response = ApiResponse<object>.Fail(primaryMessage, errors);
            context.Result = new BadRequestObjectResult(response);
        }

        public void OnActionExecuted(ActionExecutedContext context)
        {
        }

        #endregion
    }
}