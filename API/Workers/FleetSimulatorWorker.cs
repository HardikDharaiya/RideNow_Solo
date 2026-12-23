using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using API.Services;

namespace API.Workers
{
    public class FleetSimulatorWorker : BackgroundService
    {
        #region Variable Declaration

        private readonly IFleetSimulationService _fleetSimulationService;
        private readonly ILogger<FleetSimulatorWorker> _logger;

        #endregion

        #region Common

        public FleetSimulatorWorker(
            IFleetSimulationService fleetSimulationService,
            ILogger<FleetSimulatorWorker> logger)
        {
            _fleetSimulationService = fleetSimulationService;
            _logger = logger;
        }

        #endregion

        #region Events

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);

            var tickCounter = 0;

            try
            {
                await _fleetSimulationService.InitializeFleetStateAsync();
                await _fleetSimulationService.AdvanceSimulationTickAsync();
                await _fleetSimulationService.FlushTelemetryBatchToDatabaseAsync();

                while (!stoppingToken.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

                    try
                    {
                        await _fleetSimulationService.AdvanceSimulationTickAsync();
                        tickCounter++;

                        if (tickCounter % 6 == 0)
                        {
                            var flushed = await _fleetSimulationService.FlushTelemetryBatchToDatabaseAsync();
                            _logger.LogInformation("FleetSimulatorWorker persisted {Count} telemetry snapshots to partitioned t_telemetry.", flushed);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "FleetSimulatorWorker tick encountered a non-fatal error.");
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "FleetSimulatorWorker initialization paused due to a non-fatal error.");
            }
        }

        #endregion
    }
}