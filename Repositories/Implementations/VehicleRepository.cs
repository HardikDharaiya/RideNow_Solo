using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class VehicleRepository : IVehicleRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public VehicleRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<PagedResult<Vehicle>> GetPagedAsync(
            int page,
            int pageSize,
            string? search,
            int? categoryId,
            int? locationId,
            string? status,
            string? sortField,
            string? sortDir)
        {
            var safePage = page < 1 ? 1 : page;
            var safePageSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safePageSize;

            var orderByColumn = ResolveSafeSortColumn(sortField);
            var orderDirection = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";

            const string countSql = @"
                SELECT COUNT(v.c_vehicleid)
                FROM t_vehicle AS v
                INNER JOIN t_category AS c
                    ON v.c_categoryid = c.c_categoryid
                INNER JOIN t_location AS l
                    ON v.c_locationid = l.c_locationid
                WHERE (v.c_isactive = TRUE OR @status = 'Retired' OR @search IS NOT NULL)
                  AND (@categoryId IS NULL OR v.c_categoryid = @categoryId)
                  AND (@locationId IS NULL OR v.c_locationid = @locationId)
                  AND (@status IS NULL OR v.c_status = @status)
                  AND
                  (
                      @search IS NULL
                      OR v.c_brand ILIKE @searchPattern
                      OR v.c_modelname ILIKE @searchPattern
                      OR v.c_registrationnumber ILIKE @searchPattern
                      OR l.c_city ILIKE @searchPattern
                      OR (v.c_specs->>'fuelType') ILIKE @searchPattern
                      OR (v.c_specs->>'transmission') ILIKE @searchPattern
                  );";

            var dataSql = $@"
                SELECT
                    v.c_vehicleid,
                    v.c_categoryid,
                    v.c_locationid,
                    v.c_registrationnumber,
                    v.c_brand,
                    v.c_modelname,
                    v.c_manufactureyear,
                    v.c_color,
                    v.c_status,
                    v.c_mileagekm,
                    v.c_lastservicemileagekm,
                    v.c_lastservicedate,
                    v.c_fuelpercent,
                    v.c_primaryimage,
                    v.c_specs::TEXT,
                    v.c_features::TEXT,
                    v.c_isactive,
                    v.c_createdat,
                    v.c_updatedat,
                    c.c_categoryname,
                    c.c_depositpercent,
                    l.c_locationname,
                    l.c_city,
                    r.c_hourlyrate,
                    r.c_dailyrate,
                    r.c_weeklyrate,
                    r.c_extrakmrate,
                    r.c_includedkmperday
                FROM t_vehicle AS v
                INNER JOIN t_category AS c
                    ON v.c_categoryid = c.c_categoryid
                INNER JOIN t_location AS l
                    ON v.c_locationid = l.c_locationid
                INNER JOIN t_ratecard AS r
                    ON c.c_categoryid = r.c_categoryid
                WHERE (v.c_isactive = TRUE OR @status = 'Retired' OR @search IS NOT NULL)
                  AND (@categoryId IS NULL OR v.c_categoryid = @categoryId)
                  AND (@locationId IS NULL OR v.c_locationid = @locationId)
                  AND (@status IS NULL OR v.c_status = @status)
                  AND
                  (
                      @search IS NULL
                      OR v.c_brand ILIKE @searchPattern
                      OR v.c_modelname ILIKE @searchPattern
                      OR v.c_registrationnumber ILIKE @searchPattern
                      OR l.c_city ILIKE @searchPattern
                      OR (v.c_specs->>'fuelType') ILIKE @searchPattern
                      OR (v.c_specs->>'transmission') ILIKE @searchPattern
                  )
                ORDER BY {orderByColumn} {orderDirection}, v.c_vehicleid ASC
                LIMIT @limit OFFSET @offset;";

            var cleanSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
            var cleanStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim();

            var items = new List<Vehicle>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                AddFilterParameters(countCmd, cleanSearch, categoryId, locationId, cleanStatus);
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                AddFilterParameters(dataCmd, cleanSearch, categoryId, locationId, cleanStatus);
                dataCmd.Parameters.AddWithValue("@limit", safePageSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(MapVehicleFromJoinedRow(reader));
                }
            }

            return new PagedResult<Vehicle>(items, total, safePage, safePageSize);
        }

        public async Task<List<Vehicle>> GetAllForSearchIndexAsync()
        {
            const string sql = @"
                SELECT
                    vw.c_vehicleid,
                    vw.c_categoryid,
                    vw.c_locationid,
                    vw.c_registrationnumber,
                    vw.c_brand,
                    vw.c_modelname,
                    vw.c_manufactureyear,
                    vw.c_color,
                    vw.c_status,
                    vw.c_mileagekm,
                    vw.c_fuelpercent,
                    vw.c_primaryimage,
                    vw.c_specs::TEXT,
                    vw.c_features::TEXT,
                    vw.c_categoryname,
                    vw.c_depositpercent,
                    vw.c_locationname,
                    vw.c_city,
                    vw.c_hourlyrate,
                    vw.c_dailyrate,
                    vw.c_weeklyrate,
                    vw.c_extrakmrate,
                    vw.c_includedkmperday,
                    vw.c_avgrating,
                    vw.c_reviewcount
                FROM vw_vehicleavailability AS vw
                ORDER BY vw.c_vehicleid ASC;";

            var list = new List<Vehicle>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var vehicle = new Vehicle
                {
                    CVehicleId = reader.GetInt32(0),
                    CCategoryId = reader.GetInt32(1),
                    CLocationId = reader.GetInt32(2),
                    CRegistrationNumber = reader.GetString(3),
                    CBrand = reader.GetString(4),
                    CModelName = reader.GetString(5),
                    CManufactureYear = reader.GetInt32(6),
                    CColor = reader.GetString(7),
                    CStatus = reader.GetString(8),
                    CMileageKm = reader.GetInt32(9),
                    CFuelPercent = reader.GetInt32(10),
                    CPrimaryImage = reader.IsDBNull(11) ? null : reader.GetString(11),
                    CSpecs = reader.GetString(12),
                    CFeatures = reader.GetString(13),
                    CategoryName = reader.GetString(14),
                    DepositPercent = reader.GetDecimal(15),
                    LocationName = reader.GetString(16),
                    City = reader.GetString(17),
                    HourlyRate = reader.GetDecimal(18),
                    DailyRate = reader.GetDecimal(19),
                    WeeklyRate = reader.GetDecimal(20),
                    ExtraKmRate = reader.GetDecimal(21),
                    IncludedKmPerDay = reader.GetInt32(22),
                    AvgRating = reader.GetDecimal(23),
                    ReviewCount = reader.GetInt32(24),
                    CIsActive = true
                };
                list.Add(vehicle);
            }

            return list;
        }

        public async Task<Vehicle?> GetByIdAsync(int vehicleId)
        {
            const string sql = @"
                SELECT
                    v.c_vehicleid,
                    v.c_categoryid,
                    v.c_locationid,
                    v.c_registrationnumber,
                    v.c_brand,
                    v.c_modelname,
                    v.c_manufactureyear,
                    v.c_color,
                    v.c_status,
                    v.c_mileagekm,
                    v.c_lastservicemileagekm,
                    v.c_lastservicedate,
                    v.c_fuelpercent,
                    v.c_primaryimage,
                    v.c_specs::TEXT,
                    v.c_features::TEXT,
                    v.c_isactive,
                    v.c_createdat,
                    v.c_updatedat,
                    c.c_categoryname,
                    c.c_depositpercent,
                    l.c_locationname,
                    l.c_city,
                    r.c_hourlyrate,
                    r.c_dailyrate,
                    r.c_weeklyrate,
                    r.c_extrakmrate,
                    r.c_includedkmperday
                FROM t_vehicle AS v
                INNER JOIN t_category AS c
                    ON v.c_categoryid = c.c_categoryid
                INNER JOIN t_location AS l
                    ON v.c_locationid = l.c_locationid
                INNER JOIN t_ratecard AS r
                    ON c.c_categoryid = r.c_categoryid
                WHERE (v.c_vehicleid = @vehicleId)
                LIMIT 1;";

            Vehicle? vehicle = null;
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var cmd = new NpgsqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                await using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    vehicle = MapVehicleFromJoinedRow(reader);
                }
            }

            if (vehicle != null)
            {
                vehicle.GalleryImages = await GetGalleryImagesAsync(vehicleId);
            }

            return vehicle;
        }

        public async Task<bool> ExistsByPlateAsync(string registrationNumber, int? excludeVehicleId = null)
        {
            const string sql = @"
                SELECT COUNT(v.c_vehicleid)
                FROM t_vehicle AS v
                WHERE (UPPER(v.c_registrationnumber) = UPPER(@plate))
                  AND (@excludeId IS NULL OR v.c_vehicleid <> @excludeId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@plate", registrationNumber.Trim());
            cmd.Parameters.Add(new NpgsqlParameter("@excludeId", NpgsqlDbType.Integer) { Value = (object?)excludeVehicleId ?? DBNull.Value });

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar) > 0;
        }

        public async Task<int> CreateAsync(Vehicle vehicle)
        {
            const string sql = @"
                INSERT INTO t_vehicle
                (
                    c_categoryid,
                    c_locationid,
                    c_registrationnumber,
                    c_brand,
                    c_modelname,
                    c_manufactureyear,
                    c_color,
                    c_status,
                    c_mileagekm,
                    c_lastservicemileagekm,
                    c_lastservicedate,
                    c_fuelpercent,
                    c_primaryimage,
                    c_specs,
                    c_features,
                    c_isactive
                )
                VALUES
                (
                    @categoryId,
                    @locationId,
                    @registrationNumber,
                    @brand,
                    @modelName,
                    @manufactureYear,
                    @color,
                    @status,
                    @mileageKm,
                    @lastServiceMileageKm,
                    @lastServiceDate,
                    @fuelPercent,
                    @primaryImage,
                    @specs,
                    @features,
                    TRUE
                )
                RETURNING c_vehicleid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            var safeLastServiceKm = vehicle.CLastServiceMileageKm > vehicle.CMileageKm
                ? vehicle.CMileageKm
                : vehicle.CLastServiceMileageKm;

            cmd.Parameters.AddWithValue("@categoryId", vehicle.CCategoryId);
            cmd.Parameters.AddWithValue("@locationId", vehicle.CLocationId);
            cmd.Parameters.AddWithValue("@registrationNumber", vehicle.CRegistrationNumber.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@brand", vehicle.CBrand.Trim());
            cmd.Parameters.AddWithValue("@modelName", vehicle.CModelName.Trim());
            cmd.Parameters.AddWithValue("@manufactureYear", vehicle.CManufactureYear);
            cmd.Parameters.AddWithValue("@color", vehicle.CColor.Trim());
            cmd.Parameters.AddWithValue("@status", string.IsNullOrWhiteSpace(vehicle.CStatus) ? "Available" : vehicle.CStatus.Trim());
            cmd.Parameters.AddWithValue("@mileageKm", vehicle.CMileageKm);
            cmd.Parameters.AddWithValue("@lastServiceMileageKm", safeLastServiceKm);
            cmd.Parameters.Add(new NpgsqlParameter("@lastServiceDate", NpgsqlDbType.Date) { Value = vehicle.CLastServiceDate.Date });
            cmd.Parameters.AddWithValue("@fuelPercent", vehicle.CFuelPercent);
            cmd.Parameters.AddWithValue("@primaryImage", string.IsNullOrWhiteSpace(vehicle.CPrimaryImage) ? "/assets/vehicles/placeholder-car.svg" : vehicle.CPrimaryImage);
            cmd.Parameters.Add(new NpgsqlParameter("@specs", NpgsqlDbType.Jsonb) { Value = string.IsNullOrWhiteSpace(vehicle.CSpecs) ? "{}" : vehicle.CSpecs });
            cmd.Parameters.Add(new NpgsqlParameter("@features", NpgsqlDbType.Jsonb) { Value = string.IsNullOrWhiteSpace(vehicle.CFeatures) ? "[]" : vehicle.CFeatures });

            try
            {
                var scalar = await cmd.ExecuteScalarAsync();
                return Convert.ToInt32(scalar);
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "23505")
            {
                throw new BusinessRuleException(MessageConstants.DuplicateRegistrationPlate, 409);
            }
        }

        public async Task<bool> UpdateAsync(Vehicle vehicle)
        {
            const string sql = @"
                UPDATE t_vehicle
                SET
                    c_categoryid = @categoryId,
                    c_locationid = @locationId,
                    c_registrationnumber = @registrationNumber,
                    c_brand = @brand,
                    c_modelname = @modelName,
                    c_manufactureyear = @manufactureYear,
                    c_color = @color,
                    c_status = @status,
                    c_isactive = CASE WHEN (@status = 'Retired') THEN FALSE ELSE TRUE END,
                    c_mileagekm = @mileageKm,
                    c_lastservicemileagekm = @lastServiceMileageKm,
                    c_lastservicedate = @lastServiceDate,
                    c_fuelpercent = @fuelPercent,
                    c_primaryimage = COALESCE(@primaryImage, c_primaryimage),
                    c_specs = @specs,
                    c_features = @features,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_vehicleid = @vehicleId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            var safeLastServiceKm = vehicle.CLastServiceMileageKm > vehicle.CMileageKm
                ? vehicle.CMileageKm
                : vehicle.CLastServiceMileageKm;

            var cleanStatus = string.IsNullOrWhiteSpace(vehicle.CStatus) ? "Available" : vehicle.CStatus.Trim();

            cmd.Parameters.AddWithValue("@vehicleId", vehicle.CVehicleId);
            cmd.Parameters.AddWithValue("@categoryId", vehicle.CCategoryId);
            cmd.Parameters.AddWithValue("@locationId", vehicle.CLocationId);
            cmd.Parameters.AddWithValue("@registrationNumber", vehicle.CRegistrationNumber.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@brand", vehicle.CBrand.Trim());
            cmd.Parameters.AddWithValue("@modelName", vehicle.CModelName.Trim());
            cmd.Parameters.AddWithValue("@manufactureYear", vehicle.CManufactureYear);
            cmd.Parameters.AddWithValue("@color", vehicle.CColor.Trim());
            cmd.Parameters.AddWithValue("@status", cleanStatus);
            cmd.Parameters.AddWithValue("@mileageKm", vehicle.CMileageKm);
            cmd.Parameters.AddWithValue("@lastServiceMileageKm", safeLastServiceKm);
            cmd.Parameters.Add(new NpgsqlParameter("@lastServiceDate", NpgsqlDbType.Date) { Value = vehicle.CLastServiceDate.Date });
            cmd.Parameters.AddWithValue("@fuelPercent", vehicle.CFuelPercent);
            cmd.Parameters.Add(new NpgsqlParameter("@primaryImage", NpgsqlDbType.Varchar) { Value = string.IsNullOrWhiteSpace(vehicle.CPrimaryImage) ? DBNull.Value : vehicle.CPrimaryImage });
            cmd.Parameters.Add(new NpgsqlParameter("@specs", NpgsqlDbType.Jsonb) { Value = string.IsNullOrWhiteSpace(vehicle.CSpecs) ? "{}" : vehicle.CSpecs });
            cmd.Parameters.Add(new NpgsqlParameter("@features", NpgsqlDbType.Jsonb) { Value = string.IsNullOrWhiteSpace(vehicle.CFeatures) ? "[]" : vehicle.CFeatures });

            try
            {
                var affected = await cmd.ExecuteNonQueryAsync();
                return affected > 0;
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "23505")
            {
                throw new BusinessRuleException(MessageConstants.DuplicateRegistrationPlate, 409);
            }
        }

        public async Task<bool> UpdateStatusAsync(int vehicleId, string status)
        {
            const string sql = @"
                UPDATE t_vehicle
                SET
                    c_status = @status,
                    c_isactive = CASE WHEN (@status = 'Retired') THEN FALSE ELSE TRUE END,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_vehicleid = @vehicleId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
            cmd.Parameters.AddWithValue("@status", status.Trim());

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<bool> UpdateMileageAndFuelAsync(int vehicleId, int mileageKm, int fuelPercent)
        {
            const string sql = @"
                UPDATE t_vehicle
                SET
                    c_mileagekm = GREATEST(c_mileagekm, @mileageKm),
                    c_fuelpercent = @fuelPercent,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_vehicleid = @vehicleId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
            cmd.Parameters.AddWithValue("@mileageKm", mileageKm);
            cmd.Parameters.AddWithValue("@fuelPercent", fuelPercent);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<bool> SoftDeleteAsync(int vehicleId)
        {
            const string refCountSql = @"
                SELECT
                    (SELECT COUNT(b.c_bookingid) FROM t_booking AS b WHERE b.c_vehicleid = @vehicleId)
                    + (SELECT COUNT(mj.c_maintenancejobid) FROM t_maintenancejob AS mj WHERE mj.c_vehicleid = @vehicleId)
                    + (SELECT COUNT(i.c_inspectionid) FROM t_inspection AS i WHERE i.c_vehicleid = @vehicleId);";

            const string hardDeleteSql = @"
                DELETE FROM t_vehicle
                WHERE (c_vehicleid = @vehicleId);";

            const string softRetireAndFreePlateSql = @"
                UPDATE t_vehicle
                SET
                    c_isactive = FALSE,
                    c_status = 'Retired',
                    c_registrationnumber = LEFT(c_registrationnumber, 13) || '-R' || c_vehicleid::TEXT,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_vehicleid = @vehicleId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            var refCount = 0;
            await using (var countCmd = new NpgsqlCommand(refCountSql, conn))
            {
                countCmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                var scalar = await countCmd.ExecuteScalarAsync();
                refCount = Convert.ToInt32(scalar);
            }

            if (refCount == 0)
            {
                await using var delCmd = new NpgsqlCommand(hardDeleteSql, conn);
                delCmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                var deleted = await delCmd.ExecuteNonQueryAsync();
                return deleted > 0;
            }

            await using var retireCmd = new NpgsqlCommand(softRetireAndFreePlateSql, conn);
            retireCmd.Parameters.AddWithValue("@vehicleId", vehicleId);
            var updated = await retireCmd.ExecuteNonQueryAsync();
            return updated > 0;
        }

        public async Task<int> AddGalleryImageAsync(VehicleImage image)
        {
            const string sql = @"
                INSERT INTO t_vehicleimage
                (
                    c_vehicleid,
                    c_imagepath,
                    c_caption,
                    c_sortorder
                )
                VALUES
                (
                    @vehicleId,
                    @imagePath,
                    @caption,
                    @sortOrder
                )
                RETURNING c_vehicleimageid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@vehicleId", image.CVehicleId);
            cmd.Parameters.AddWithValue("@imagePath", image.CImagePath);
            cmd.Parameters.AddWithValue("@caption", string.IsNullOrWhiteSpace(image.CCaption) ? DBNull.Value : image.CCaption.Trim());
            cmd.Parameters.AddWithValue("@sortOrder", image.CSortOrder < 1 ? 1 : image.CSortOrder);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<List<VehicleImage>> GetGalleryImagesAsync(int vehicleId)
        {
            const string sql = @"
                SELECT
                    vi.c_vehicleimageid,
                    vi.c_vehicleid,
                    vi.c_imagepath,
                    vi.c_caption,
                    vi.c_sortorder,
                    vi.c_createdat
                FROM t_vehicleimage AS vi
                WHERE (vi.c_vehicleid = @vehicleId)
                ORDER BY vi.c_sortorder ASC, vi.c_vehicleimageid ASC;";

            var images = new List<VehicleImage>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                images.Add(new VehicleImage
                {
                    CVehicleImageId = reader.GetInt32(0),
                    CVehicleId = reader.GetInt32(1),
                    CImagePath = reader.GetString(2),
                    CCaption = reader.IsDBNull(3) ? null : reader.GetString(3),
                    CSortOrder = reader.GetInt32(4),
                    CCreatedAt = reader.GetFieldValue<DateTime>(5)
                });
            }

            return images;
        }

        private static string ResolveSafeSortColumn(string? sortField)
        {
            if (string.IsNullOrWhiteSpace(sortField))
            {
                return "v.c_vehicleid";
            }

            return sortField.Trim().ToLowerInvariant() switch
            {
                "cbrand" or "brand" => "v.c_brand",
                "cmodelname" or "modelname" => "v.c_modelname",
                "cregistrationnumber" or "registrationnumber" => "v.c_registrationnumber",
                "cmanufactureyear" or "manufactureyear" => "v.c_manufactureyear",
                "cmileagekm" or "mileagekm" => "v.c_mileagekm",
                "cfuelpercent" or "fuelpercent" => "v.c_fuelpercent",
                "cstatus" or "status" => "v.c_status",
                "categoryname" => "c.c_categoryname",
                "locationname" => "l.c_locationname",
                "city" => "l.c_city",
                "dailyrate" => "r.c_dailyrate",
                _ => "v.c_vehicleid"
            };
        }

        private static void AddFilterParameters(
            NpgsqlCommand cmd,
            string? cleanSearch,
            int? categoryId,
            int? locationId,
            string? cleanStatus)
        {
            cmd.Parameters.Add(new NpgsqlParameter("@categoryId", NpgsqlDbType.Integer) { Value = (object?)categoryId ?? DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@locationId", NpgsqlDbType.Integer) { Value = (object?)locationId ?? DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@status", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@search", NpgsqlDbType.Varchar) { Value = (object?)cleanSearch ?? DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@searchPattern", NpgsqlDbType.Varchar) { Value = cleanSearch == null ? DBNull.Value : $"%{cleanSearch}%" });
        }

        private static Vehicle MapVehicleFromJoinedRow(NpgsqlDataReader reader)
        {
            return new Vehicle
            {
                CVehicleId = reader.GetInt32(0),
                CCategoryId = reader.GetInt32(1),
                CLocationId = reader.GetInt32(2),
                CRegistrationNumber = reader.GetString(3),
                CBrand = reader.GetString(4),
                CModelName = reader.GetString(5),
                CManufactureYear = reader.GetInt32(6),
                CColor = reader.GetString(7),
                CStatus = reader.GetString(8),
                CMileageKm = reader.GetInt32(9),
                CLastServiceMileageKm = reader.GetInt32(10),
                CLastServiceDate = reader.GetFieldValue<DateTime>(11),
                CFuelPercent = reader.GetInt32(12),
                CPrimaryImage = reader.IsDBNull(13) ? null : reader.GetString(13),
                CSpecs = reader.GetString(14),
                CFeatures = reader.GetString(15),
                CIsActive = reader.GetBoolean(16),
                CCreatedAt = reader.GetFieldValue<DateTime>(17),
                CUpdatedAt = reader.GetFieldValue<DateTime>(18),
                CategoryName = reader.GetString(19),
                DepositPercent = reader.GetDecimal(20),
                LocationName = reader.GetString(21),
                City = reader.GetString(22),
                HourlyRate = reader.GetDecimal(23),
                DailyRate = reader.GetDecimal(24),
                WeeklyRate = reader.GetDecimal(25),
                ExtraKmRate = reader.GetDecimal(26),
                IncludedKmPerDay = reader.GetInt32(27)
            };
        }

        #endregion
    }
}