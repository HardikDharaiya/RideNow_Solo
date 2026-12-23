using System;

namespace API.Services
{
    public class TelemetryState
    {
        #region Variable Declaration

        public int VehicleId { get; set; }

        public int? BookingId { get; set; }

        public string RegistrationNumber { get; set; } = string.Empty;

        public string Brand { get; set; } = string.Empty;

        public string ModelName { get; set; } = string.Empty;

        public string CategoryName { get; set; } = string.Empty;

        public string VehicleStatus { get; set; } = "Available";

        public string CurrentCity { get; set; } = "Surat";

        public decimal Latitude { get; set; }

        public decimal Longitude { get; set; }

        public decimal SpeedKmh { get; set; }

        public int HeadingDegrees { get; set; }

        public int FuelPercent { get; set; } = 100;

        public int OdometerKm { get; set; }

        public string StatusFlag { get; set; } = "Normal";

        public int RouteIndex { get; set; }

        public int WaypointIndex { get; set; }

        public double SegmentProgress { get; set; }

        public bool IsCruising { get; set; }

        public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}