using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace API.Middleware
{
    public class SecurityHeadersMiddleware
    {
        #region Variable Declaration

        private readonly RequestDelegate _next;

        #endregion

        #region Common

        public SecurityHeadersMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        #endregion

        #region Events

        public async Task InvokeAsync(HttpContext context)
        {
            var correlationId = context.Request.Headers["X-Correlation-Id"].ToString();
            if (string.IsNullOrWhiteSpace(correlationId))
            {
                correlationId = Guid.NewGuid().ToString("N");
            }

            context.Items["CorrelationId"] = correlationId;

            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers["X-Correlation-Id"] = correlationId;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "geolocation=(), camera=(), microphone=()";

                if (!context.Request.Path.StartsWithSegments("/swagger"))
                {
                    headers["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data: blob: https://*.tile.openstreetmap.org; connect-src 'self' https://localhost:7101 http://localhost:5101 https://localhost:7201 http://localhost:5201; frame-ancestors 'none';";
                }

                return Task.CompletedTask;
            });

            await _next(context);
        }

        #endregion
    }
}