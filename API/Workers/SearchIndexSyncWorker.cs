using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Repositories.Interfaces;

namespace API.Workers
{
    public class SearchIndexSyncWorker : BackgroundService
    {
        #region Variable Declaration

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<SearchIndexSyncWorker> _logger;

        #endregion

        #region Common

        public SearchIndexSyncWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<SearchIndexSyncWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        #endregion

        #region Events

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var searchRepository = scope.ServiceProvider.GetRequiredService<ISearchRepository>();
                var vehicleRepository = scope.ServiceProvider.GetRequiredService<IVehicleRepository>();

                await searchRepository.EnsureIndexCreatedAsync();
                var vehicles = await vehicleRepository.GetAllForSearchIndexAsync();
                await searchRepository.BulkIndexVehiclesAsync(vehicles);

                _logger.LogInformation("SearchIndexSyncWorker indexed {Count} active vehicles into Elasticsearch d_vehicles.", vehicles.Count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SearchIndexSyncWorker initial sync skipped due to non-fatal Elasticsearch warning.");
            }
        }

        #endregion
    }
}