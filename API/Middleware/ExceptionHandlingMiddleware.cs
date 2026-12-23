using System;
using System.Collections.Generic;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Repositories.Models;

namespace API.Middleware
{
    public class ExceptionHandlingMiddleware
    {
        #region Variable Declaration

        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware> _logger;

        #endregion

        #region Common

        public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        #endregion

        #region Events

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                await HandleExceptionAsync(context, ex);
            }
        }

        #endregion

        #region Functions

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var correlationId = context.Items.ContainsKey("CorrelationId")
                ? context.Items["CorrelationId"]?.ToString()
                : context.TraceIdentifier;

            int statusCode;
            string message;

            if (exception is BusinessRuleException businessEx)
            {
                statusCode = businessEx.StatusCode;
                message = businessEx.Message;
                _logger.LogWarning(exception, "Business rule violation [{CorrelationId}]: {Message}", correlationId, message);
            }
            else if (exception is NotFoundException notFoundEx)
            {
                statusCode = (int)HttpStatusCode.NotFound;
                message = notFoundEx.Message;
                _logger.LogWarning(exception, "Resource not found [{CorrelationId}]: {Message}", correlationId, message);
            }
            else if (exception is UnauthorizedAccessException)
            {
                statusCode = (int)HttpStatusCode.Unauthorized;
                message = MessageConstants.UnauthorizedAccess;
                _logger.LogWarning(exception, "Unauthorized access [{CorrelationId}]", correlationId);
            }
            else
            {
                statusCode = (int)HttpStatusCode.InternalServerError;
                message = MessageConstants.UnexpectedServerCondition;
                _logger.LogError(exception, "Unhandled exception [{CorrelationId}] on {Method} {Path}", correlationId, context.Request.Method, context.Request.Path);
            }

            if (context.Response.HasStarted)
            {
                return;
            }

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json; charset=utf-8";

            var responsePayload = ApiResponse<object>.Fail(message, new List<string> { $"CorrelationId: {correlationId}" });
            var jsonOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var json = JsonSerializer.Serialize(responsePayload, jsonOptions);
            await context.Response.WriteAsync(json);
        }

        #endregion
    }
}