using System;
using System.Threading.Tasks;
using Xunit;
using API.Services;
using Repositories.Models;

namespace RideNow.Tests
{
    public class PaymentGatewayTests
    {
        #region Functions

        [Theory]
        [InlineData("4111111111111111", true)]
        [InlineData("4111 1111 1111 1111", true)]
        [InlineData("5555555555554444", true)]
        [InlineData("4111111111111112", false)]
        [InlineData("1234567890123456", false)]
        [InlineData("4111", false)]
        [InlineData("", false)]
        public void ValidateLuhnChecksum_EvaluatesCardNumbersAccurately(string cardNumber, bool expectedValid)
        {
            var service = new PaymentGatewayService(null!, null!, null!, null);

            var isValid = service.ValidateLuhnChecksum(cardNumber);

            Assert.Equal(expectedValid, isValid);
        }

        [Theory]
        [InlineData("4111111111111111", "Visa")]
        [InlineData("5555555555554444", "Mastercard")]
        [InlineData("2221000000000009", "Mastercard")]
        [InlineData("6070930000000001", "RuPay")]
        [InlineData("6521000000000001", "RuPay")]
        [InlineData("8100000000000001", "RuPay")]
        [InlineData("378282246310005", "Card")]
        public void DetectCardBrand_IdentifiesSupportedNetworks(string cardNumber, string expectedBrand)
        {
            var service = new PaymentGatewayService(null!, null!, null!, null);

            var brand = service.DetectCardBrand(cardNumber);

            Assert.Equal(expectedBrand, brand);
        }

        [Fact]
        public async Task ProcessBookingPaymentAsync_MissingIdempotencyKey_ThrowsBusinessRuleException()
        {
            var service = new PaymentGatewayService(null!, null!, null!, null);
            var request = new PaymentProcessRequest
            {
                BookingId = 1,
                IdempotencyKey = "   ",
                Gateway = "UPI",
                UpiId = "aarav.patel@okaxis"
            };

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.ProcessBookingPaymentAsync(2, "Customer", request));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(MessageConstants.ValidationSummaryError, ex.Message);
        }

        #endregion
    }
}