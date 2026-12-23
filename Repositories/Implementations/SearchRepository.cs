using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class SearchRepository : ISearchRepository
    {
        #region Variable Declaration

        private readonly HttpClient _httpClient;
        private readonly ILogger<SearchRepository> _logger;
        private readonly string _indexName;
        private Uri _activeBaseUri;

        #endregion

        #region Common

        public SearchRepository(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<SearchRepository> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
            _indexName = configuration["Elasticsearch:VehicleIndex"] ?? "d_vehicles";

            var baseUriStr = configuration["Elasticsearch:Uri"] ?? "http://localhost:9200";
            _activeBaseUri = new Uri(baseUriStr.TrimEnd('/'));
            _httpClient.BaseAddress = _activeBaseUri;

            var username = configuration["Elasticsearch:Username"] ?? "elastic";
            var password = configuration["Elasticsearch:Password"] ?? string.Empty;
            if (!string.IsNullOrEmpty(password))
            {
                var authBytes = Encoding.UTF8.GetBytes($"{username}:{password}");
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));
            }
        }

        #endregion

        #region Functions

        public async Task EnsureIndexCreatedAsync()
        {
            try
            {
                using var headResponse = await SendElasticRequestAsync(baseUri =>
                    new HttpRequestMessage(HttpMethod.Head, new Uri(baseUri, $"/{_indexName}")));

                if (headResponse.IsSuccessStatusCode)
                {
                    return;
                }

                var mappingPayload = new
                {
                    settings = new
                    {
                        number_of_shards = 1,
                        number_of_replicas = 0
                    },
                    mappings = new
                    {
                        properties = new Dictionary<string, object>
                        {
                            ["vehicleId"] = new { type = "integer" },
                            ["categoryId"] = new { type = "integer" },
                            ["categoryName"] = new { type = "keyword" },
                            ["locationId"] = new { type = "integer" },
                            ["locationName"] = new { type = "text", fields = new { keyword = new { type = "keyword" } } },
                            ["city"] = new { type = "keyword" },
                            ["registrationNumber"] = new { type = "keyword" },
                            ["brand"] = new { type = "text", fields = new { keyword = new { type = "keyword" } } },
                            ["modelName"] = new { type = "text", fields = new { keyword = new { type = "keyword" } } },
                            ["searchTitle"] = new { type = "text" },
                            ["manufactureYear"] = new { type = "integer" },
                            ["color"] = new { type = "keyword" },
                            ["status"] = new { type = "keyword" },
                            ["transmission"] = new { type = "keyword" },
                            ["fuelType"] = new { type = "keyword" },
                            ["seats"] = new { type = "integer" },
                            ["luggageBags"] = new { type = "integer" },
                            ["mileageKmpl"] = new { type = "float" },
                            ["horsepower"] = new { type = "integer" },
                            ["hourlyRate"] = new { type = "float" },
                            ["dailyRate"] = new { type = "float" },
                            ["weeklyRate"] = new { type = "float" },
                            ["depositPercent"] = new { type = "float" },
                            ["primaryImage"] = new { type = "keyword", index = false },
                            ["avgRating"] = new { type = "float" },
                            ["reviewCount"] = new { type = "integer" },
                            ["features"] = new { type = "keyword" },
                            ["specsRaw"] = new { type = "keyword", index = false },
                            ["featuresRaw"] = new { type = "keyword", index = false }
                        }
                    }
                };

                var jsonBytes = JsonSerializer.Serialize(mappingPayload);
                using var putResponse = await SendElasticRequestAsync(baseUri =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Put, new Uri(baseUri, $"/{_indexName}"));
                    req.Content = new StringContent(jsonBytes, Encoding.UTF8, "application/json");
                    return req;
                });

                if (!putResponse.IsSuccessStatusCode)
                {
                    var body = await putResponse.Content.ReadAsStringAsync();
                    _logger.LogWarning("Elasticsearch index creation returned {StatusCode}: {Body}", putResponse.StatusCode, body);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "EnsureIndexCreatedAsync encountered a non-fatal connection warning.");
            }
        }

        public async Task BulkIndexVehiclesAsync(IEnumerable<Vehicle> vehicles)
        {
            try
            {
                var sb = new StringBuilder();
                var count = 0;

                foreach (var vehicle in vehicles)
                {
                    if (!vehicle.CIsActive || string.Equals(vehicle.CStatus, "Retired", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var actionLine = JsonSerializer.Serialize(new
                    {
                        index = new
                        {
                            _index = _indexName,
                            _id = vehicle.CVehicleId.ToString()
                        }
                    });

                    var docLine = JsonSerializer.Serialize(BuildSearchDocument(vehicle));
                    sb.Append(actionLine).Append('\n').Append(docLine).Append('\n');
                    count++;
                }

                if (count == 0)
                {
                    return;
                }

                var ndjsonPayload = sb.ToString();
                using var response = await SendElasticRequestAsync(baseUri =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, $"/{_indexName}/_bulk?refresh=true"));
                    req.Content = new StringContent(ndjsonPayload, Encoding.UTF8, "application/x-ndjson");
                    return req;
                });

                if (!response.IsSuccessStatusCode)
                {
                    var errBody = await response.Content.ReadAsStringAsync();
                    _logger.LogWarning("Elasticsearch bulk index returned {StatusCode}: {Body}", response.StatusCode, errBody);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "BulkIndexVehiclesAsync skipped due to Elasticsearch connection error.");
            }
        }

        public async Task IndexVehicleAsync(Vehicle vehicle)
        {
            try
            {
                if (!vehicle.CIsActive || string.Equals(vehicle.CStatus, "Retired", StringComparison.OrdinalIgnoreCase))
                {
                    await DeleteVehicleFromIndexAsync(vehicle.CVehicleId);
                    return;
                }

                var docJson = JsonSerializer.Serialize(BuildSearchDocument(vehicle));
                using var response = await SendElasticRequestAsync(baseUri =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Put, new Uri(baseUri, $"/{_indexName}/_doc/{vehicle.CVehicleId}?refresh=true"));
                    req.Content = new StringContent(docJson, Encoding.UTF8, "application/json");
                    return req;
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "IndexVehicleAsync skipped for vehicle {VehicleId}.", vehicle.CVehicleId);
            }
        }

        public async Task DeleteVehicleFromIndexAsync(int vehicleId)
        {
            try
            {
                using var response = await SendElasticRequestAsync(baseUri =>
                    new HttpRequestMessage(HttpMethod.Delete, new Uri(baseUri, $"/{_indexName}/_doc/{vehicleId}?refresh=true")));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "DeleteVehicleFromIndexAsync skipped for vehicle {VehicleId}.", vehicleId);
            }
        }

        public async Task<Dictionary<string, object?>> SearchVehiclesAsync(
            string? queryText,
            int? categoryId,
            string? city,
            string? transmission,
            string? fuelType,
            int? minSeats,
            decimal? minPrice,
            decimal? maxPrice,
            List<int>? excludedVehicleIds,
            string? sortBy,
            int page,
            int pageSize)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 9 : (pageSize > 48 ? 48 : pageSize);
            var fromOffset = (safePage - 1) * safeSize;

            var filterClauses = new List<object>();
            var mustNotClauses = new List<object>();

            filterClauses.Add(new { term = new Dictionary<string, object> { ["status"] = "Available" } });

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                filterClauses.Add(new { term = new Dictionary<string, object> { ["categoryId"] = categoryId.Value } });
            }

            if (!string.IsNullOrWhiteSpace(city))
            {
                filterClauses.Add(new { term = new Dictionary<string, object> { ["city"] = city.Trim() } });
            }

            if (!string.IsNullOrWhiteSpace(transmission))
            {
                filterClauses.Add(new { term = new Dictionary<string, object> { ["transmission"] = transmission.Trim() } });
            }

            if (!string.IsNullOrWhiteSpace(fuelType))
            {
                filterClauses.Add(new { term = new Dictionary<string, object> { ["fuelType"] = fuelType.Trim() } });
            }

            if (minSeats.HasValue && minSeats.Value > 0)
            {
                filterClauses.Add(new { range = new Dictionary<string, object> { ["seats"] = new { gte = minSeats.Value } } });
            }

            if (minPrice.HasValue || maxPrice.HasValue)
            {
                var priceRange = new Dictionary<string, object>();
                if (minPrice.HasValue)
                {
                    priceRange["gte"] = minPrice.Value;
                }
                if (maxPrice.HasValue)
                {
                    priceRange["lte"] = maxPrice.Value;
                }
                filterClauses.Add(new { range = new Dictionary<string, object> { ["dailyRate"] = priceRange } });
            }

            if (excludedVehicleIds != null && excludedVehicleIds.Count > 0)
            {
                mustNotClauses.Add(new { terms = new Dictionary<string, object> { ["vehicleId"] = excludedVehicleIds } });
            }

            var sortClause = BuildSortList(sortBy, !string.IsNullOrWhiteSpace(queryText));

            var cleanMust = new List<object>();
            if (!string.IsNullOrWhiteSpace(queryText))
            {
                cleanMust.Add(new
                {
                    multi_match = new
                    {
                        query = queryText.Trim(),
                        fields = new[] { "brand^3", "modelName^3", "searchTitle^2", "locationName", "city^2", "categoryName", "fuelType", "transmission" },
                        fuzziness = "AUTO"
                    }
                });
            }

            var searchPayload = new
            {
                from = fromOffset,
                size = safeSize,
                track_total_hits = true,
                query = new
                {
                    @bool = new
                    {
                        must = cleanMust,
                        filter = filterClauses,
                        must_not = mustNotClauses
                    }
                },
                sort = sortClause,
                aggs = new
                {
                    by_category = new { terms = new { field = "categoryName", size = 10 } },
                    by_transmission = new { terms = new { field = "transmission", size = 10 } },
                    by_fuel = new { terms = new { field = "fuelType", size = 10 } },
                    by_city = new { terms = new { field = "city", size = 15 } }
                }
            };

            var searchJson = JsonSerializer.Serialize(searchPayload);
            using var response = await SendElasticRequestAsync(baseUri =>
            {
                var req = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, $"/{_indexName}/_search"));
                req.Content = new StringContent(searchJson, Encoding.UTF8, "application/json");
                return req;
            });

            response.EnsureSuccessStatusCode();

            var rawJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;

            var totalHits = root.GetProperty("hits").GetProperty("total").GetProperty("value").GetInt32();
            var vehicles = new List<Vehicle>();

            foreach (var hit in root.GetProperty("hits").GetProperty("hits").EnumerateArray())
            {
                var src = hit.GetProperty("_source");
                vehicles.Add(MapSourceToVehicle(src));
            }

            var facets = new Dictionary<string, Dictionary<string, int>>
            {
                ["categories"] = ExtractBuckets(root, "by_category"),
                ["transmissions"] = ExtractBuckets(root, "by_transmission"),
                ["fuelTypes"] = ExtractBuckets(root, "by_fuel"),
                ["cities"] = ExtractBuckets(root, "by_city")
            };

            return new Dictionary<string, object?>
            {
                ["data"] = vehicles,
                ["total"] = totalHits,
                ["page"] = safePage,
                ["pageSize"] = safeSize,
                ["facets"] = facets,
                ["searchEngine"] = "elasticsearch"
            };
        }

        public async Task<List<string>> SuggestVehiclesAsync(string prefixText, int limit = 8)
        {
            var suggestions = new List<string>();
            if (string.IsNullOrWhiteSpace(prefixText))
            {
                return suggestions;
            }

            var cleanPrefix = prefixText.Trim();
            var suggestPayload = new
            {
                size = limit,
                _source = new[] { "brand", "modelName", "city", "categoryName" },
                query = new
                {
                    @bool = new
                    {
                        filter = new object[]
                        {
                            new { term = new Dictionary<string, object> { ["status"] = "Available" } }
                        },
                        should = new object[]
                        {
                            new { match_phrase_prefix = new { searchTitle = new { query = cleanPrefix, boost = 3.0 } } },
                            new { wildcard = new Dictionary<string, object> { ["brand.keyword"] = new { value = $"*{cleanPrefix}*", case_insensitive = true } } },
                            new { wildcard = new Dictionary<string, object> { ["modelName.keyword"] = new { value = $"*{cleanPrefix}*", case_insensitive = true } } }
                        },
                        minimum_should_match = 1
                    }
                }
            };

            var suggestJson = JsonSerializer.Serialize(suggestPayload);
            using var response = await SendElasticRequestAsync(baseUri =>
            {
                var req = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, $"/{_indexName}/_search"));
                req.Content = new StringContent(suggestJson, Encoding.UTF8, "application/json");
                return req;
            });

            if (!response.IsSuccessStatusCode)
            {
                return suggestions;
            }

            var rawJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(rawJson);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var hit in doc.RootElement.GetProperty("hits").GetProperty("hits").EnumerateArray())
            {
                var src = hit.GetProperty("_source");
                var brand = src.TryGetProperty("brand", out var bEl) ? bEl.GetString() : string.Empty;
                var model = src.TryGetProperty("modelName", out var mEl) ? mEl.GetString() : string.Empty;
                var city = src.TryGetProperty("city", out var cEl) ? cEl.GetString() : string.Empty;
                var label = $"{brand} {model} ({city})".Trim();
                if (!string.IsNullOrWhiteSpace(label) && seen.Add(label))
                {
                    suggestions.Add(label);
                }
            }

            return suggestions;
        }

        private async Task<HttpResponseMessage> SendElasticRequestAsync(Func<Uri, HttpRequestMessage> requestFactory)
        {
            try
            {
                var request = requestFactory(_activeBaseUri);
                return await _httpClient.SendAsync(request);
            }
            catch (HttpRequestException)
            {
                var fallbackScheme = string.Equals(_activeBaseUri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
                    ? "http"
                    : "https";
                var builder = new UriBuilder(_activeBaseUri)
                {
                    Scheme = fallbackScheme,
                    Port = _activeBaseUri.Port
                };
                _activeBaseUri = builder.Uri;
                _httpClient.BaseAddress = _activeBaseUri;

                var retryRequest = requestFactory(_activeBaseUri);
                return await _httpClient.SendAsync(retryRequest);
            }
        }

        private static object BuildSearchDocument(Vehicle vehicle)
        {
            string transmission = "Automatic";
            string fuelType = "Petrol";
            int seats = 5;
            int luggageBags = 3;
            double mileageKmpl = 18.0;
            int horsepower = 110;

            try
            {
                if (!string.IsNullOrWhiteSpace(vehicle.CSpecs))
                {
                    using var specDoc = JsonDocument.Parse(vehicle.CSpecs);
                    var root = specDoc.RootElement;
                    if (root.TryGetProperty("transmission", out var trEl) && trEl.ValueKind == JsonValueKind.String)
                    {
                        transmission = trEl.GetString() ?? "Automatic";
                    }
                    if (root.TryGetProperty("fuelType", out var flEl) && flEl.ValueKind == JsonValueKind.String)
                    {
                        fuelType = flEl.GetString() ?? "Petrol";
                    }
                    if (root.TryGetProperty("seats", out var stEl) && stEl.TryGetInt32(out var parsedSeats))
                    {
                        seats = parsedSeats;
                    }
                    if (root.TryGetProperty("luggageBags", out var lgEl) && lgEl.TryGetInt32(out var parsedBags))
                    {
                        luggageBags = parsedBags;
                    }
                    if (root.TryGetProperty("mileageKmpl", out var mlEl) && mlEl.TryGetDouble(out var parsedMl))
                    {
                        mileageKmpl = parsedMl;
                    }
                    if (root.TryGetProperty("horsepower", out var hpEl) && hpEl.TryGetInt32(out var parsedHp))
                    {
                        horsepower = parsedHp;
                    }
                }
            }
            catch
            {
            }

            var featuresList = new List<string>();
            try
            {
                if (!string.IsNullOrWhiteSpace(vehicle.CFeatures))
                {
                    using var featDoc = JsonDocument.Parse(vehicle.CFeatures);
                    if (featDoc.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in featDoc.RootElement.EnumerateArray())
                        {
                            var str = item.GetString();
                            if (!string.IsNullOrWhiteSpace(str))
                            {
                                featuresList.Add(str);
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            return new
            {
                vehicleId = vehicle.CVehicleId,
                categoryId = vehicle.CCategoryId,
                categoryName = vehicle.CategoryName ?? string.Empty,
                locationId = vehicle.CLocationId,
                locationName = vehicle.LocationName ?? string.Empty,
                city = vehicle.City ?? string.Empty,
                registrationNumber = vehicle.CRegistrationNumber,
                brand = vehicle.CBrand,
                modelName = vehicle.CModelName,
                searchTitle = $"{vehicle.CBrand} {vehicle.CModelName} {vehicle.CategoryName} {vehicle.City} {fuelType} {transmission}",
                manufactureYear = vehicle.CManufactureYear,
                color = vehicle.CColor,
                status = vehicle.CStatus,
                transmission = transmission,
                fuelType = fuelType,
                seats = seats,
                luggageBags = luggageBags,
                mileageKmpl = mileageKmpl,
                horsepower = horsepower,
                hourlyRate = vehicle.HourlyRate,
                dailyRate = vehicle.DailyRate,
                weeklyRate = vehicle.WeeklyRate,
                depositPercent = vehicle.DepositPercent,
                primaryImage = vehicle.CPrimaryImage ?? "/assets/vehicles/placeholder-car.svg",
                avgRating = vehicle.AvgRating,
                reviewCount = vehicle.ReviewCount,
                features = featuresList,
                specsRaw = vehicle.CSpecs ?? "{}",
                featuresRaw = vehicle.CFeatures ?? "[]"
            };
        }

        private static List<object> BuildSortList(string? sortBy, bool hasQueryText)
        {
            var sortList = new List<object>();

            switch (sortBy?.Trim().ToLowerInvariant())
            {
                case "price_asc":
                    sortList.Add(new Dictionary<string, object> { ["dailyRate"] = new { order = "asc" } });
                    break;
                case "price_desc":
                    sortList.Add(new Dictionary<string, object> { ["dailyRate"] = new { order = "desc" } });
                    break;
                case "rating_desc":
                    sortList.Add(new Dictionary<string, object> { ["avgRating"] = new { order = "desc" } });
                    break;
                case "year_desc":
                    sortList.Add(new Dictionary<string, object> { ["manufactureYear"] = new { order = "desc" } });
                    break;
                default:
                    if (hasQueryText)
                    {
                        sortList.Add("_score");
                    }
                    sortList.Add(new Dictionary<string, object> { ["dailyRate"] = new { order = "asc" } });
                    break;
            }

            sortList.Add(new Dictionary<string, object> { ["vehicleId"] = new { order = "asc" } });
            return sortList;
        }

        private static Vehicle MapSourceToVehicle(JsonElement src)
        {
            return new Vehicle
            {
                CVehicleId = src.TryGetProperty("vehicleId", out var vid) ? vid.GetInt32() : 0,
                CCategoryId = src.TryGetProperty("categoryId", out var cid) ? cid.GetInt32() : 0,
                CategoryName = src.TryGetProperty("categoryName", out var cName) ? cName.GetString() : string.Empty,
                CLocationId = src.TryGetProperty("locationId", out var lid) ? lid.GetInt32() : 0,
                LocationName = src.TryGetProperty("locationName", out var lName) ? lName.GetString() : string.Empty,
                City = src.TryGetProperty("city", out var city) ? city.GetString() : string.Empty,
                CRegistrationNumber = src.TryGetProperty("registrationNumber", out var reg) ? reg.GetString() ?? string.Empty : string.Empty,
                CBrand = src.TryGetProperty("brand", out var br) ? br.GetString() ?? string.Empty : string.Empty,
                CModelName = src.TryGetProperty("modelName", out var md) ? md.GetString() ?? string.Empty : string.Empty,
                CManufactureYear = src.TryGetProperty("manufactureYear", out var yr) ? yr.GetInt32() : 2024,
                CColor = src.TryGetProperty("color", out var col) ? col.GetString() ?? string.Empty : string.Empty,
                CStatus = src.TryGetProperty("status", out var st) ? st.GetString() ?? "Available" : "Available",
                HourlyRate = src.TryGetProperty("hourlyRate", out var hr) ? hr.GetDecimal() : 0m,
                DailyRate = src.TryGetProperty("dailyRate", out var dr) ? dr.GetDecimal() : 0m,
                WeeklyRate = src.TryGetProperty("weeklyRate", out var wr) ? wr.GetDecimal() : 0m,
                DepositPercent = src.TryGetProperty("depositPercent", out var dp) ? dp.GetDecimal() : 15m,
                CPrimaryImage = src.TryGetProperty("primaryImage", out var img) ? img.GetString() : "/assets/vehicles/placeholder-car.svg",
                AvgRating = src.TryGetProperty("avgRating", out var avg) ? avg.GetDecimal() : 0m,
                ReviewCount = src.TryGetProperty("reviewCount", out var rc) ? rc.GetInt32() : 0,
                CSpecs = src.TryGetProperty("specsRaw", out var spRaw) ? spRaw.GetString() ?? "{}" : "{}",
                CFeatures = src.TryGetProperty("featuresRaw", out var ftRaw) ? ftRaw.GetString() ?? "[]" : "[]",
                CIsActive = true
            };
        }

        private static Dictionary<string, int> ExtractBuckets(JsonElement root, string aggName)
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (!root.TryGetProperty("aggregations", out var aggs))
            {
                return result;
            }
            if (!aggs.TryGetProperty(aggName, out var aggObj))
            {
                return result;
            }
            if (!aggObj.TryGetProperty("buckets", out var buckets) || buckets.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var bucket in buckets.EnumerateArray())
            {
                var key = bucket.TryGetProperty("key", out var kEl) ? kEl.GetString() : null;
                var count = bucket.TryGetProperty("doc_count", out var cEl) ? cEl.GetInt32() : 0;
                if (!string.IsNullOrWhiteSpace(key))
                {
                    result[key] = count;
                }
            }

            return result;
        }

        #endregion
    }
}