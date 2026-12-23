var ReceiptPage = (function () {
    var bookingId = 1;
    var currentInvoiceNumber = "INV-RN-2026-00001";

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard(null)) {
            return;
        }

        var rawId = $("#secBookingReceipt").attr("data-booking-id");
        bookingId = parseInt(rawId, 10) || 1;

        try {
            var role = sessionStorage.getItem("rn_user_role");
            if (role === "Admin") {
                $("#lnkBackAdminBookings").removeClass("d-none");
            }
        } catch (err) {
        }

        loadReceipt();
    }

    function loadReceipt() {
        $("#lblReceiptAlert").addClass("d-none").text("");

        ApiClient.get("/api/payment/receipt/" + bookingId).done(function (res) {
            if (!res || !res.success || !res.data) {
                $("#lblReceiptAlert").text(RideNowMessages.unexpectedServerCondition).removeClass("d-none");
                return;
            }
            renderReceipt(res.data);
        }).fail(function (jqxhr) {
            $("#lblReceiptAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function sanitizeInstrument(detail) {
        if (!detail) {
            return "Verified Instrument";
        }
        return String(detail).replace(/\u00e2\u20ac\u00a2/g, "\u2022");
    }

    function renderReceipt(p) {
        var st = p.cStatus || "Completed";
        var badge = $("#lblReceiptStatusBadge").removeClass("rn-badge-success rn-badge-warning rn-badge-danger").text(st);
        if (st === "Completed" || st === "Confirmed") {
            badge.addClass("rn-badge-success");
        } else if (st === "Refunded" || st === "Cancelled") {
            badge.addClass("rn-badge-danger");
        } else {
            badge.addClass("rn-badge-warning");
        }

        currentInvoiceNumber = p.cInvoiceNumber || ("INV-RN-" + bookingId);

        $("#lblInvoiceNumber").text(currentInvoiceNumber);
        $("#lblBookingReference").text(p.bookingReference || ("RN-" + bookingId));
        $("#lblPaidAtDate").text(RideNowCommon.formatDateTimeDisplay(p.cPaidAt));

        $("#lblCustomerName").text(p.customerName || "Registered Driver");
        $("#lblCustomerEmail").text(p.customerEmail || "");
        $("#lblGatewayName").text(p.cGateway || "UPI");
        $("#lblInstrumentDetail").text(sanitizeInstrument(p.cPaymentMethodDetail));
        $("#lblGatewayToken").text(p.cGatewayToken || "-");

        $("#lblVehicleTitle").text(p.vehicleTitle || "Fleet Vehicle");
        $("#lblRegistrationNumber").text(p.registrationNumber || "GJ-05");
        $("#lblPickupHub").text(p.pickupLocationName || "Surat Hub");
        $("#lblReturnHub").text(p.returnLocationName || "Surat Hub");
        $("#lblTripWindow").text(
            RideNowCommon.formatDateTimeDisplay(p.pickupTimestamp) +
            " to " +
            RideNowCommon.formatDateTimeDisplay(p.returnTimestamp)
        );

        var baseAmt = Number(p.baseRate) || 0;
        var extrasAmt = Number(p.extrasAmount) || 0;
        var discountAmt = Number(p.discountAmount) || 0;
        var taxableAmt = Math.max(0, (baseAmt + extrasAmt) - discountAmt);
        var cgstAmt = Number(p.cCgstAmount) || 0;
        var sgstAmt = Number(p.cSgstAmount) || 0;
        var depositAmt = Number(p.depositAmount) || 0;
        var totalAmt = Number(p.cAmount) || (taxableAmt + cgstAmt + sgstAmt + depositAmt);

        $("#lblRowBaseRate").text(RideNowCommon.formatInr(baseAmt));
        $("#lblRowExtras").text(RideNowCommon.formatInr(extrasAmt));
        $("#lblRowDiscount").text("- " + RideNowCommon.formatInr(discountAmt));
        $("#lblRowTaxable").text(RideNowCommon.formatInr(taxableAmt));
        $("#lblRowCgst").text(RideNowCommon.formatInr(cgstAmt));
        $("#lblRowSgst").text(RideNowCommon.formatInr(sgstAmt));
        $("#lblRowDeposit").text(RideNowCommon.formatInr(depositAmt));
        $("#lblRowGrandTotal").text(RideNowCommon.formatInr(totalAmt));

        $("#lblIdempotencyFooter").text("Idempotency Ref: " + (p.cIdempotencyKey || "-"));
    }

    function downloadPdfInvoice() {
        $("#lblReceiptAlert").addClass("d-none").text("");

        var token = null;
        try {
            token = sessionStorage.getItem("rn_access_token");
        } catch (err) {
        }

        var pdfUrl = ApiClient.buildUrl("/api/payment/receipt/" + bookingId + "/pdf");
        $("#btnDownloadPdf").prop("disabled", true);
        $("#lblBtnDownloadPdf").text("Generating PDF...");

        window.fetch(pdfUrl, {
            method: "GET",
            headers: token ? { "Authorization": "Bearer " + token } : {}
        }).then(function (resp) {
            if (resp.status === 401) {
                throw new Error("UNAUTHORIZED");
            }
            if (!resp.ok) {
                throw new Error("PDF_UNAVAILABLE");
            }
            return resp.blob();
        }).then(function (blob) {
            var safeFileName = currentInvoiceNumber.replace(/[^A-Za-z0-9\-_]/g, "_") + ".pdf";
            var blobUrl = window.URL.createObjectURL(blob);
            var tempLink = document.createElement("a");
            tempLink.href = blobUrl;
            tempLink.download = safeFileName;
            document.body.appendChild(tempLink);
            tempLink.click();
            document.body.removeChild(tempLink);
            window.URL.revokeObjectURL(blobUrl);
            RideNowCommon.showToast(RideNowMessages.pdfInvoiceGeneratedSuccess, "success");
        }).catch(function (err) {
            if (err && err.message === "UNAUTHORIZED") {
                $("#lblReceiptAlert").text(RideNowMessages.unauthorizedAccess).removeClass("d-none");
            } else {
                window.print();
            }
        }).finally(function () {
            $("#btnDownloadPdf").prop("disabled", false);
            $("#lblBtnDownloadPdf").text("Download PDF Invoice");
        });
    }

    function bindEvents() {
        $("#btnDownloadPdf").on("click", function () {
            downloadPdfInvoice();
        });

        $("#btnPrintReceipt").on("click", function () {
            window.print();
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        loadReceipt: loadReceipt,
        downloadPdfInvoice: downloadPdfInvoice
    };
})();