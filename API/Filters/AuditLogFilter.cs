using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Filters
{
    public class AuditLogFilter : IAsyncActionFilter
    {
        #region Variable Declaration

        private static readonly string[] SensitiveKeyFragments = new[]
        {
            "password",
            "cardnumber",
            "cardcvv",
            "cvv",
            "otp",
            "token",
            "secret"
        };

        private readonly IAuditRepository _auditRepository;
        private readonly ILogger<AuditLogFilter> _logger;

        #endregion

        #region Common

        public AuditLogFilter(IAuditRepository auditRepository, ILogger<AuditLogFilter> logger)
        {
            _auditRepository = auditRepository;
            _logger = logger;
        }

        #endregion

        #region Events

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var httpMethod = context.HttpContext.Request.Method;
            var isMutation = string.Equals(httpMethod, HttpMethods.Post, StringComparison.OrdinalIgnoreCase)
                || string.Equals(httpMethod, HttpMethods.Put, StringComparison.OrdinalIgnoreCase)
                || string.Equals(httpMethod, HttpMethods.Delete, StringComparison.OrdinalIgnoreCase);

            string? serializedArgs = null;
            if (isMutation && context.ActionArguments.Count > 0)
            {
                serializedArgs = SerializeAndRedactArguments(context.ActionArguments);
            }

            var executedContext = await next();

            if (!isMutation || executedContext.Exception != null)
            {
                return;
            }

            var statusCode = executedContext.HttpContext.Response.StatusCode;
            if (statusCode < 200 || statusCode >= 300)
            {
                return;
            }

            try
            {
                var userIdStr = executedContext.HttpContext.User?.FindFirstValue(ClaimTypes.NameIdentifier);
                int? userId = null;
                if (int.TryParse(userIdStr, out var parsedId))
                {
                    userId = parsedId;
                }

                var controllerName = context.RouteData.Values["controller"]?.ToString() ?? "ApiController";
                var actionName = context.RouteData.Values["action"]?.ToString() ?? httpMethod;
                var entityId = context.RouteData.Values["id"]?.ToString();
                var ipAddress = executedContext.HttpContext.Connection.RemoteIpAddress?.ToString();
                var correlationId = executedContext.HttpContext.Items.ContainsKey("CorrelationId")
                    ? executedContext.HttpContext.Items["CorrelationId"]?.ToString()
                    : executedContext.HttpContext.TraceIdentifier;

                var auditEntry = new AuditLog
                {
                    CUserId = userId,
                    CAction = $"{httpMethod}_{controllerName}_{actionName}".ToUpperInvariant(),
                    CEntityName = controllerName,
                    CEntityId = entityId,
                    COldValues = null,
                    CNewValues = serializedArgs,
                    CIpAddress = ipAddress,
                    CCorrelationId = correlationId
                };

                await _auditRepository.WriteAuditLogAsync(auditEntry);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Audit log write skipped due to non-fatal repository error.");
            }
        }

        #endregion

        #region Functions

        private static string SerializeAndRedactArguments(IDictionary<string, object?> actionArguments)
        {
            try
            {
                var safeMap = new Dictionary<string, object?>();
                foreach (var kvp in actionArguments)
                {
                    if (kvp.Value is IFormFile || kvp.Value is IFormFileCollection || kvp.Value is Stream || kvp.Value is CancellationToken)
                    {
                        safeMap[kvp.Key] = "[BINARY_OMITTED]";
                    }
                    else
                    {
                        safeMap[kvp.Key] = kvp.Value;
                    }
                }

                var rootNode = JsonSerializer.SerializeToNode(safeMap);
                if (rootNode == null)
                {
                    return "{}";
                }

                RedactSensitiveNodes(rootNode);
                return rootNode.ToJsonString();
            }
            catch
            {
                return "{}";
            }
        }

        private static void RedactSensitiveNodes(JsonNode? node)
        {
            if (node is JsonObject jsonObject)
            {
                var keys = new List<string>();
                foreach (var prop in jsonObject)
                {
                    keys.Add(prop.Key);
                }

                foreach (var key in keys)
                {
                    if (IsSensitiveKey(key))
                    {
                        jsonObject[key] = JsonValue.Create("[REDACTED]");
                    }
                    else
                    {
                        RedactSensitiveNodes(jsonObject[key]);
                    }
                }
            }
            else if (node is JsonArray jsonArray)
            {
                foreach (var item in jsonArray)
                {
                    RedactSensitiveNodes(item);
                }
            }
        }

        private static bool IsSensitiveKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            var lower = key.Trim().ToLowerInvariant();
            foreach (var fragment in SensitiveKeyFragments)
            {
                if (lower.Contains(fragment, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}