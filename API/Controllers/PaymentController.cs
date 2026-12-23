using System;
using System.Security.Claims;
using System.Threading.Tasks;
using API.Filters;
using API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class PaymentController : ControllerBase
    {
        #region Variable Declaration

        private readonly IPaymentGatewayService _paymentGatewayService;
        private readonly IPdfInvoiceService _pdfInvoiceService;

        #endregion

        #region Common

        public PaymentController(
            IPaymentGatewayService paymentGatewayService,
            IPdfInvoiceService pdfInvoiceService)
        {
            _paymentGatewayService = paymentGatewayService;
            _pdfInvoiceService = pdfInvoiceService;
        }

        #endregion

        #region Events

        [HttpPost("process")]
        public async Task<IActionResult> ProcessPayment([FromBody] PaymentProcessRequest request)
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            var receipt = await _paymentGatewayService.ProcessBookingPaymentAsync(userId, role, request);
            return Ok(ApiResponse<Payment>.Ok(receipt, MessageConstants.BookingConfirmedSuccess));
        }

        [HttpGet("receipt/{bookingId:int}")]
        public async Task<IActionResult> GetReceipt(int bookingId)
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            var receipt = await _paymentGatewayService.GetReceiptByBookingIdAsync(bookingId, userId, role);
            return Ok(ApiResponse<Payment>.Ok(receipt, MessageConstants.PaymentReceiptLoaded));
        }

        [HttpGet("receipt/{bookingId:int}/pdf")]
        public async Task<IActionResult> DownloadReceiptPdf(int bookingId)
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            var receipt = await _paymentGatewayService.GetReceiptByBookingIdAsync(bookingId, userId, role);
            var pdfBytes = _pdfInvoiceService.GenerateGstInvoicePdf(receipt);
            var fileName = _pdfInvoiceService.BuildInvoiceFileName(receipt);

            return File(pdfBytes, "application/pdf", fileName);
        }

        [HttpPost("{bookingId:int}/refund")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> RefundPayment(int bookingId)
        {
            var refunded = await _paymentGatewayService.RefundBookingPaymentAsync(bookingId);
            if (!refunded)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            return Ok(ApiResponse<object>.Ok(new { bookingId = bookingId, status = "Refunded" }, MessageConstants.BookingCancelledSuccess));
        }

        #endregion

        #region Functions

        private int GetClaimUserId()
        {
            var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(claimValue, out var userId) || userId <= 0)
            {
                throw new UnauthorizedAccessException(MessageConstants.UnauthorizedAccess);
            }

            return userId;
        }

        private string GetClaimUserRole()
        {
            return User.FindFirstValue(ClaimTypes.Role) ?? "Customer";
        }

        #endregion
    }
}