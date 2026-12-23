using System;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MVC
{
    public class Program
    {
        #region Events

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllersWithViews();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();

            app.Use(async (context, next) =>
            {
                var nonceBytes = RandomNumberGenerator.GetBytes(16);
                var nonce = Convert.ToBase64String(nonceBytes);
                context.Items["CspNonce"] = nonce;

                var apiOrigin = builder.Configuration["ApiSettings:BaseUrl"] ?? "https://localhost:7101";
                var devWsPolicy = app.Environment.IsDevelopment()
                    ? " ws://localhost:* wss://localhost:* http://localhost:*"
                    : string.Empty;

                context.Response.OnStarting(() =>
                {
                    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                    context.Response.Headers["X-Frame-Options"] = "DENY";
                    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                    context.Response.Headers["Permissions-Policy"] = "geolocation=(), camera=(), microphone=()";
                    context.Response.Headers["Content-Security-Policy"] =
                        $"default-src 'self'; script-src 'self' 'nonce-{nonce}' 'unsafe-eval'; style-src 'self' 'unsafe-inline'; font-src 'self' data:; img-src 'self' data: blob: {apiOrigin} https://*.tile.openstreetmap.org; connect-src 'self' {apiOrigin} http://localhost:5101{devWsPolicy}; frame-ancestors 'none';";
                    return Task.CompletedTask;
                });

                await next();
            });

            app.UseStaticFiles();
            app.UseRouting();
            app.UseAuthorization();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            app.Run();
        }

        #endregion
    }
}