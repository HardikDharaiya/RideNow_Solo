using System;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using API.Services;
using Repositories.Models;

namespace RideNow.Tests
{
    public class PricingServiceTests
    {
        #region Functions

        [Fact]
        public async Task CalculatePriceQuoteAsync_ReturnBeforePickup_ThrowsBusinessRuleException()
        {
            var service = new PricingService(null!, null!, null);
            var request = new PriceQuoteRequest
            {
                VehicleId = 1,
                PickupTimestamp = DateTime.UtcNow.AddDays(3),
                ReturnTimestamp = DateTime.UtcNow.AddDays(2),
                RentalType = "Daily"
            };

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.CalculatePriceQuoteAsync(request));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(MessageConstants.BookingDatesOutOfOrder, ex.Message);
        }

        [Fact]
        public async Task CreatePricingRuleAsync_EndDateBeforeStartDate_ThrowsBusinessRuleException()
        {
            var service = new PricingService(null!, null!, null);
            var rule = new PricingRule
            {
                CRuleName = "Festive Peak",
                CRuleType = "Festival",
                CMultiplier = 1.20m,
                CStartDate = new DateTime(2027, 11, 15),
                CEndDate = new DateTime(2027, 11, 10)
            };

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreatePricingRuleAsync(rule));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(MessageConstants.BookingDatesOutOfOrder, ex.Message);
        }

        [Fact]
        public async Task CreatePromotionAsync_ValidToBeforeValidFrom_ThrowsBusinessRuleException()
        {
            var service = new PricingService(null!, null!, null);
            var promo = new Promotion
            {
                CPromoCode = "SURAT20",
                CDescription = "Seasonal offer",
                CDiscountPercent = 10m,
                CMaxDiscountAmount = 1000m,
                CValidFrom = DateTime.UtcNow.AddDays(10),
                CValidTo = DateTime.UtcNow.AddDays(5)
            };

            var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreatePromotionAsync(promo));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(MessageConstants.BookingDatesOutOfOrder, ex.Message);
        }

        [Theory]
        [InlineData("INV-RN-202611-00001", "INV-RN-202611-00001.pdf")]
        [InlineData("INV/RN 2026*01", "INV_RN_2026_01.pdf")]
        public void BuildInvoiceFileName_SanitizesInvoiceNumber(string rawInvoice, string expectedFileName)
        {
            var pdfService = new PdfInvoiceService();
            var payment = new Payment
            {
                CBookingId = 1,
                CInvoiceNumber = rawInvoice
            };

            var fileName = pdfService.BuildInvoiceFileName(payment);

            Assert.Equal(expectedFileName, fileName);
        }

        [Fact]
        public void GenerateGstInvoicePdf_ValidReceipt_ProducesValidPdfBytes()
        {
            var pdfService = new PdfInvoiceService();
            var receipt = new Payment
            {
                CPaymentId = 10,
                CBookingId = 100,
                CInvoiceNumber = "INV-RN-202611-00100",
                BookingReference = "RN-20261126-10001",
                CIdempotencyKey = "IDEMP-TEST-100",
                CGateway = "UPI",
                CPaymentMethodDetail = "aarav.patel@okaxis",
                CGatewayToken = "TOK-UPI-TEST100",
                CustomerName = "Aarav Patel",
                CustomerEmail = "aarav.patel@ridenow.in",
                VehicleTitle = "Hyundai Creta SX(O) Diesel AT",
                RegistrationNumber = "GJ-05-RN-3001",
                PickupLocationName = "Surat International Airport Hub",
                ReturnLocationName = "Surat International Airport Hub",
                PickupTimestamp = DateTime.UtcNow.AddDays(1),
                ReturnTimestamp = DateTime.UtcNow.AddDays(3),
                BaseRate = 5500.00m,
                ExtrasAmount = 450.00m,
                DiscountAmount = 550.00m,
                CCgstAmount = 486.00m,
                CSgstAmount = 486.00m,
                DepositAmount = 990.00m,
                CAmount = 7362.00m,
                CStatus = "Completed",
                CPaidAt = DateTime.UtcNow
            };

            var pdfBytes = pdfService.GenerateGstInvoicePdf(receipt);
            var header = Encoding.ASCII.GetString(pdfBytes, 0, 5);

            Assert.True(pdfBytes.Length > 5000);
            Assert.Equal("%PDF-", header);
        }

        #endregion
    }
}