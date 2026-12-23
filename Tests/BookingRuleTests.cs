using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using API.Services;
using Repositories.Models;

namespace RideNow.Tests
{
    public class BookingRuleTests
    {
        #region Functions

        [Fact]
        public void BuildSlotKey_ReturnsDeterministicUtcSlotKey()
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
            var service = new AvailabilityService(null!, null!, null!, config, null);
            var pickup = new DateTime(2027, 7, 1, 9, 30, 0, DateTimeKind.Utc);
            var ret = new DateTime(2027, 7, 3, 14, 15, 0, DateTimeKind.Utc);

            var slotKey = service.BuildSlotKey(pickup, ret);

            Assert.Equal("202707010930_202707031415", slotKey);
        }

        [Fact]
        public async Task EnsureVehicleAvailableAsync_ReturnNotAfterPickup_ThrowsBusinessRuleException()
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
            var service = new AvailabilityService(null!, null!, null!, config, null);
            var dt = DateTime.UtcNow.AddDays(2);

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.EnsureVehicleAvailableAsync(1, dt, dt));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(MessageConstants.BookingDatesOutOfOrder, ex.Message);
        }

        [Fact]
        public async Task CreateBookingAsync_PickupInPast_ThrowsBusinessRuleException()
        {
            var service = new BookingService(null!, null!, null!, null!, null!, null!, null, null, null);
            var request = new BookingCreateRequest
            {
                VehicleId = 1,
                PickupLocationId = 1,
                ReturnLocationId = 1,
                RentalType = "Daily",
                PickupTimestamp = DateTime.UtcNow.AddHours(-3),
                ReturnTimestamp = DateTime.UtcNow.AddDays(1)
            };

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateBookingAsync(2, request));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(MessageConstants.BookingPickupInPast, ex.Message);
        }

        [Fact]
        public async Task CreateBookingAsync_ReturnBeforePickup_ThrowsBusinessRuleException()
        {
            var service = new BookingService(null!, null!, null!, null!, null!, null!, null, null, null);
            var request = new BookingCreateRequest
            {
                VehicleId = 1,
                PickupLocationId = 1,
                ReturnLocationId = 1,
                RentalType = "Daily",
                PickupTimestamp = DateTime.UtcNow.AddDays(4),
                ReturnTimestamp = DateTime.UtcNow.AddDays(2)
            };

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateBookingAsync(2, request));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(MessageConstants.BookingDatesOutOfOrder, ex.Message);
        }

        [Fact]
        public async Task ExtendBookingAsync_MissingPaymentInstrument_ThrowsBusinessRuleException()
        {
            var service = new BookingService(null!, null!, null!, null!, null!, null!, null, null, null);
            var request = new BookingExtendRequest
            {
                NewReturnTimestamp = DateTime.UtcNow.AddDays(5),
                Gateway = "UPI",
                UpiId = ""
            };

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.ExtendBookingAsync(1, 2, request));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(MessageConstants.PaymentUpiFormat, ex.Message);
        }

        [Theory]
        [InlineData("SignUp", "signup")]
        [InlineData("register", "signup")]
        [InlineData("ForgotPassword", "forgotpassword")]
        [InlineData("ResetPassword", "forgotpassword")]
        [InlineData("ChangePassword", "changepassword")]
        [InlineData("BookingConfirm", "bookingconfirm")]
        [InlineData("", "signup")]
        public void NormalizePurpose_MapsAliasesConsistently(string rawPurpose, string expected)
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
            var emailService = new EmailService(config, NullLogger<EmailService>.Instance);
            var otpService = new OtpService(emailService, NullLogger<OtpService>.Instance, null);

            var result = otpService.NormalizePurpose(rawPurpose);

            Assert.Equal(expected, result);
        }

        [Fact]
        public async Task OtpService_InvalidFormatAndMaxAttempts_EnforcesLockout()
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
            var emailService = new EmailService(config, NullLogger<EmailService>.Instance);
            var otpService = new OtpService(emailService, NullLogger<OtpService>.Instance, null);
            var testEmail = $"xunit_{Guid.NewGuid():N}@example.com";

            var (delivered, expiresAtUtc) = await otpService.SendOtpAsync(testEmail, "SignUp");
            Assert.False(delivered);
            Assert.True(expiresAtUtc > DateTime.UtcNow.AddMinutes(4));

            var fmtEx = await Assert.ThrowsAsync<BusinessRuleException>(() => otpService.VerifyOtpAsync(testEmail, "SignUp", "12AB"));
            Assert.Equal(400, fmtEx.StatusCode);
            Assert.Equal(MessageConstants.OtpFormatRequired, fmtEx.Message);

            var attempt1 = await Assert.ThrowsAsync<BusinessRuleException>(() => otpService.VerifyOtpAsync(testEmail, "SignUp", "000001"));
            Assert.Equal(400, attempt1.StatusCode);

            var attempt2 = await Assert.ThrowsAsync<BusinessRuleException>(() => otpService.VerifyOtpAsync(testEmail, "SignUp", "000002"));
            Assert.Equal(400, attempt2.StatusCode);

            var attempt3 = await Assert.ThrowsAsync<BusinessRuleException>(() => otpService.VerifyOtpAsync(testEmail, "SignUp", "000003"));
            Assert.Equal(429, attempt3.StatusCode);
            Assert.Equal(MessageConstants.OtpMaxAttemptsReached, attempt3.Message);
        }

        #endregion
    }
}