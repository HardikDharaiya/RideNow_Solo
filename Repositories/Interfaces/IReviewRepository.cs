using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IReviewRepository
    {
        #region Functions

        Task<List<Review>> GetByVehicleIdAsync(int vehicleId);

        Task<List<Review>> GetRecentTestimonialsAsync(int limit = 6);

        Task<bool> ExistsForBookingAsync(int bookingId);

        Task<int> CreateAsync(Review review);

        #endregion
    }
}