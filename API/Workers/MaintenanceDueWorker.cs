using System;
using System.Threading;
using System.Threading.Tasks;
using API.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace API.Workers
{
    public class MaintenanceDueWorker : BackgroundService
    {
        #region Variable Declaration

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<MaintenanceDueWorker> _logger;

        #endregion

        #region Common

        public MaintenanceDueWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<MaintenanceDueWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        #endregion

        #region Events

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var maintenanceService = scope.ServiceProvider.GetRequiredService<IMaintenanceService>();
                    var dueAlerts = await maintenanceService.ScanAndNotifyDueVehiclesAsync();

                    _logger.LogInformation("MaintenanceDueWorker scanned vw_maintenancedue and detected {Count} threshold alerts.", dueAlerts);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "MaintenanceDueWorker cycle encountered a non-fatal error.");
                }

                await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            }
        }

        #endregion
    }
}   