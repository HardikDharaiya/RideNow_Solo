var MyBookingsPage = (function () {
    var statusCombo = null;
    var extendWindow = null;
    var reviewWindow = null;
    var newReturnPicker = null;
    var ratingCombo = null;
    var currentPage = 1;
    var pageSize = 8;
    var totalBookings = 0;
    var bookingsById = {};
    var activeExtendBooking = null;
    var extendIdempotencyKey = "";

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard(null)) {
            return;
        }

        RideNowCommon.initViewModeToggle(
            "rn_mybookings_view_mode",
            "#lstMyBookingCards",
            "#btnMyBookingsGrid",
            "#btnMyBookingsList",
            "list"
        );

        statusCombo = $("#cmbStatusFilter").kendoDropDownList({
            optionLabel: "All reservation statuses",
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Pending Payment", value: "Pending" },
                { text: "Confirmed", value: "Confirmed" },
                { text: "Active Trip", value: "Active" },
                { text: "Completed", value: "Completed" },
                { text: "Cancelled", value: "Cancelled" }
            ],
            change: function () {
                currentPage = 1;
                loadMyBookings();
            }
        }).data("kendoDropDownList");

        if ($.fn.kendoDateTimePicker) {
            newReturnPicker = $("#txtNewReturnDateTime").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                value: new Date(Date.now() + 86400000 * 4),
                change: function () {
                    recalculateExtensionQuote();
                }
            }).data("kendoDateTimePicker");
        }

        ratingCombo = $("#cmbReviewRating").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "5 Stars \u2014 Exceptional Vehicle & Service", value: "5" },
                { text: "4 Stars \u2014 Very Good Experience", value: "4" },
                { text: "3 Stars \u2014 Satisfactory", value: "3" },
                { text: "2 Stars \u2014 Below Expectations", value: "2" },
                { text: "1 Star \u2014 Poor Experience", value: "1" }
            ],
            value: "5"
        }).data("kendoDropDownList");

        extendWindow = $("#wndExtendBooking").removeClass("d-none").kendoWindow({
            title: "Extend Reservation & Settle GST Difference",
            modal: true,
            visible: false,
            resizable: false,
            width: "560px",
            actions: ["Close"]
        }).data("kendoWindow");

        reviewWindow = $("#wndSubmitReview").removeClass("d-none").kendoWindow({
            title: "Rate Your Completed Trip",
            modal: true,
            visible: false,
            resizable: false,
            width: "500px",
            actions: ["Close"]
        }).data("kendoWindow");

        loadMyBookings();
    }

    function loadMyBookings() {
        $("#lblMyBookingsAlert").addClass("d-none").text("");
        var statusVal = statusCombo ? statusCombo.value() : "";

        ApiClient.get("/api/booking/my", {
            page: currentPage,
            pageSize: pageSize,
            status: statusVal || null
        }).done(function (res) {
            if (!res || !res.success || !res.data) {
                $("#lblMyBookingsEmpty").removeClass("d-none");
                return;
            }
            var list = Array.isArray(res.data.data) ? res.data.data : [];
            totalBookings = typeof res.data.total === "number" ? res.data.total : list.length;
            renderBookingCards(list);
            updatePager();
        }).fail(function (jqxhr) {
            $("#lblMyBookingsAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function renderBookingCards(bookings) {
        var container = $("#lstMyBookingCards").empty();
        bookingsById = {};

        if (!bookings || bookings.length === 0) {
            $("#lblMyBookingsEmpty").removeClass("d-none");
            return;
        }
        $("#lblMyBookingsEmpty").addClass("d-none");

        for (var i = 0; i < bookings.length; i++) {
            var b = bookings[i];
            bookingsById[b.cBookingId] = b;

            var col = $('<div class="col-6 col-md-6"></div>');
            var card = $('<article class="rn-ticket-card p-3 h-100 justify-content-between"></article>');
            var bodyWrap = $('<div class="w-100"></div>');

            var topRow = $('<div class="d-flex flex-wrap justify-content-between align-items-center gap-1 mb-2"></div>');
            var refWrap = $('<div class="d-flex flex-wrap align-items-center gap-1"></div>');
            refWrap.append($('<span class="fw-bold font-monospace small"></span>').text(b.cBookingReference));
            refWrap.append($('<span class="rn-spec-chip rn-car-secondary-meta"></span>').text(b.cRentalType || "Daily"));

            var statusClass = "rn-badge-primary";
            if (b.cStatus === "Confirmed" || b.cStatus === "Completed") {
                statusClass = "rn-badge-success";
            } else if (b.cStatus === "Pending") {
                statusClass = "rn-badge-warning";
            } else if (b.cStatus === "Cancelled") {
                statusClass = "rn-badge-danger";
            }
            var statusBadge = $('<span class="rn-badge ' + statusClass + '"></span>').text(b.cStatus);
            topRow.append(refWrap).append(statusBadge);

            var mainRow = $('<div class="row g-2 align-items-center"></div>');
            var colInfo = $('<div class="col-12 col-md-5"></div>');
            colInfo.append($('<h2 class="h5 mb-1"></h2>').text((b.vehicleBrand || "") + " " + (b.vehicleModelName || "")));
            colInfo.append($('<p class="small text-muted-ink mb-1"></p>').text("Plate: " + (b.registrationNumber || "") + " \u2022 " + (b.categoryName || "")));
            colInfo.append($('<p class="small text-muted-ink mb-0 rn-car-secondary-meta"></p>').text("Hub: " + (b.pickupLocationName || "") + " -> " + (b.returnLocationName || "")));

            var colDates = $('<div class="col-12 col-md-4 small"></div>');
            colDates.append($("<div></div>").append($('<span class="text-muted-ink">Out: </span>')).append($("<strong></strong>").text(RideNowCommon.formatDateTimeDisplay(b.cPickupTimestamp))));
            colDates.append($("<div></div>").append($('<span class="text-muted-ink">In: </span>')).append($("<strong></strong>").text(RideNowCommon.formatDateTimeDisplay(b.cReturnTimestamp))));
            if (b.cStatus === "Cancelled" && b.cRefundAmount > 0) {
                colDates.append($('<div class="mt-1 rn-car-secondary-meta"></div>').append($('<span class="rn-spec-chip"></span>').text("Refunded: " + RideNowCommon.formatInr(b.cRefundAmount))));
            }

            var colPrice = $('<div class="col-12 col-md-3 text-md-end"></div>');
            colPrice.append('<div class="small text-muted-ink rn-car-secondary-meta">Total (18% GST)</div>');
            colPrice.append($('<div class="h6 fw-bold mb-2"></div>').text(RideNowCommon.formatInr(b.cTotalAmount)));

            var btnGroup = $('<div class="d-flex flex-wrap justify-content-md-end gap-1"></div>');
            var receiptLink = $('<a class="btn-rn-outline px-2 py-1 small"></a>')
                .attr("href", "/Booking/Receipt/" + b.cBookingId)
                .text("Invoice");
            btnGroup.append(receiptLink);

            if (b.cStatus === "Pending" || b.cStatus === "Confirmed" || b.cStatus === "Active") {
                var btnExt = $('<button type="button" class="btn-rn-outline px-2 py-1 small btn-open-extend"></button>')
                    .attr("data-id", b.cBookingId)
                    .text("Extend");
                btnGroup.append(btnExt);
            }

            if (b.cStatus === "Pending" || b.cStatus === "Confirmed") {
                var btnCan = $('<button type="button" class="btn-rn-danger px-2 py-1 small btn-cancel-booking"></button>')
                    .attr("data-id", b.cBookingId)
                    .attr("data-ref", b.cBookingReference)
                    .text("Cancel");
                btnGroup.append(btnCan);
            }

            if (b.cStatus === "Completed" && !b.hasReview) {
                var btnRev = $('<button type="button" class="btn-rn-accent px-2 py-1 small btn-open-review"></button>')
                    .attr("data-id", b.cBookingId)
                    .attr("data-vid", b.cVehicleId)
                    .text("Rate");
                btnGroup.append(btnRev);
            }

            colPrice.append(btnGroup);
            mainRow.append(colInfo).append(colDates).append(colPrice);
            bodyWrap.append(topRow).append('<div class="rn-ticket-perforation my-2"></div>').append(mainRow);
            card.append(bodyWrap);
            col.append(card);
            container.append(col);
        }
    }

    function updatePager() {
        var totalPages = Math.max(1, Math.ceil(totalBookings / pageSize));
        $("#lblMyBookingsPageInfo").text("Page " + currentPage + " of " + totalPages + " (" + totalBookings + " reservations)");
        $("#btnPrevMyBookings").prop("disabled", currentPage <= 1);
        $("#btnNextMyBookings").prop("disabled", currentPage >= totalPages);
    }

    function promptCancelBooking(bookingid, bookingref) {
        if (!window.Swal) {
            return;
        }

        Swal.fire({
            title: "Cancel reservation " + bookingref + "?",
            text: "Cancellations made 24+ hours before pickup receive a 100% refund. Cancellations inside 24 hours incur a 15% policy fee on rental base.",
            input: "text",
            inputValue: "Travel schedule changed",
            inputLabel: "Reason for cancellation",
            showCancelButton: true,
            confirmButtonText: "Confirm cancellation",
            cancelButtonText: "Keep reservation"
        }).then(function (result) {
            if (result.isConfirmed && result.value) {
                ApiClient.post("/api/booking/" + bookingid + "/cancel", {
                    cancellationReason: $.trim(result.value) || "Customer cancelled online"
                }).done(function (res) {
                    if (res && res.success) {
                        RideNowCommon.showToast(res.message || RideNowMessages.bookingCancelledSuccess, "success");
                        loadMyBookings();
                    }
                }).fail(function (jqxhr) {
                    RideNowCommon.showToast(ApiClient.extractErrorMessage(jqxhr), "error");
                });
            }
        });
    }

    function openExtendModal(bookingid) {
        var b = bookingsById[bookingid];
        if (!b) {
            return;
        }

        activeExtendBooking = b;
        extendIdempotencyKey = "IDEMP-EXT-" + bookingid + "-" + Date.now();

        $("#lblExtendAlert").addClass("d-none").text("");
        $("#txtExtendBookingId").val(String(bookingid));
        $("#txtCurrentReturnReadonly").val(RideNowCommon.formatDateTimeDisplay(b.cReturnTimestamp));
        $("#lblExtPrevTotal").text(RideNowCommon.formatInr(b.cTotalAmount || 0));

        $("#rdoExtUpi").prop("checked", true);
        $("#pnlExtGatewayUpi").removeClass("d-none");
        $("#pnlExtGatewayCard, #pnlExtGatewayWallet").addClass("d-none");

        var curDate = new Date(b.cReturnTimestamp);
        var nextDay = new Date(curDate.getTime() + 86400000);
        if (newReturnPicker) {
            newReturnPicker.min(new Date(curDate.getTime() + 3600000));
            newReturnPicker.value(nextDay);
        }

        extendWindow.center().open();
        recalculateExtensionQuote();
    }

    function recalculateExtensionQuote() {
        $("#lblExtendAlert").addClass("d-none").text("");
        if (!activeExtendBooking) {
            return;
        }

        var newDate = newReturnPicker ? newReturnPicker.value() : null;
        var prevReturn = new Date(activeExtendBooking.cReturnTimestamp);
        if (!(newDate instanceof Date) || newDate <= prevReturn) {
            $("#lblExtendAlert").text(RideNowMessages.bookingDatesOutOfOrder).removeClass("d-none");
            $("#btnConfirmExtend").prop("disabled", true);
            return;
        }

        var pickupDate = new Date(activeExtendBooking.cPickupTimestamp);
        var addedHours = Math.max(1, Math.round((newDate.getTime() - prevReturn.getTime()) / 3600000));
        var addedDays = Math.max(1, Math.ceil(addedHours / 24));
        $("#lblExtDurationSummary").text("+" + addedDays + " day(s) (" + addedHours + " hrs)");

        ApiClient.post("/api/pricing/quote", {
            vehicleId: activeExtendBooking.cVehicleId,
            pickupTimestamp: pickupDate.toISOString(),
            returnTimestamp: newDate.toISOString(),
            rentalType: activeExtendBooking.cRentalType || "Daily",
            promoCode: null,
            extrasAmount: Number(activeExtendBooking.cExtrasAmount || 0)
        }).done(function (res) {
            if (res && res.success && res.data) {
                var q = res.data;
                var prevTotal = Number(activeExtendBooking.cTotalAmount || 0);
                var prevGst = Number(activeExtendBooking.cGstAmount || 0);
                var newTotal = Number(q.cTotalAmount || prevTotal);
                var newGst = Number(q.cGstAmount || prevGst);
                var deltaPayable = Math.max(0, newTotal - prevTotal);
                var deltaGst = Math.max(0, newGst - prevGst);

                $("#lblExtNewTotal").text(RideNowCommon.formatInr(newTotal));
                $("#lblExtDeltaGst").text(RideNowCommon.formatInr(deltaGst));
                $("#lblExtPayableNow").text(RideNowCommon.formatInr(deltaPayable));
                $("#lblBtnConfirmExtend").text("Pay " + RideNowCommon.formatInr(deltaPayable) + " & Extend");
                $("#btnConfirmExtend").prop("disabled", false);
            }
        }).fail(function (jqxhr) {
            $("#lblExtendAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function passesLuhnCheck(cardnumber) {
        var digitsOnly = (cardnumber || "").replace(/\D/g, "");
        if (digitsOnly.length < 13 || digitsOnly.length > 19) {
            return false;
        }
        var sum = 0;
        var shouldDouble = false;
        for (var i = digitsOnly.length - 1; i >= 0; i--) {
            var digit = parseInt(digitsOnly.charAt(i), 10);
            if (shouldDouble) {
                digit *= 2;
                if (digit > 9) {
                    digit -= 9;
                }
            }
            sum += digit;
            shouldDouble = !shouldDouble;
        }
        return (sum % 10) === 0;
    }

    function submitExtendBooking() {
        $("#lblExtendAlert").addClass("d-none").text("");
        var bookingId = parseInt($("#txtExtendBookingId").val(), 10) || 0;
        var newDate = newReturnPicker ? newReturnPicker.value() : null;

        if (!bookingId || !(newDate instanceof Date)) {
            $("#lblExtendAlert").text(RideNowMessages.bookingDatesOutOfOrder).removeClass("d-none");
            return;
        }

        var gateway = $(".rdo-ext-gateway:checked").val() || "UPI";
        var upiVal = $.trim($("#txtExtUpiId").val());
        var cardVal = $.trim($("#txtExtCardNumber").val()).replace(/\s+/g, "");
        var expVal = $.trim($("#txtExtCardExpiry").val());
        var cvvVal = $.trim($("#txtExtCardCvv").val());

        if (gateway === "UPI" && !/^[\w.\-]+@[\w.\-]+$/.test(upiVal)) {
            $("#lblExtendAlert").text(RideNowMessages.paymentUpiFormat).removeClass("d-none");
            return;
        }

        if (gateway === "Card") {
            if (!passesLuhnCheck(cardVal)) {
                $("#lblExtendAlert").text(RideNowMessages.paymentCardNumberFormat).removeClass("d-none");
                return;
            }
            if (!/^(0[1-9]|1[0-2])\/\d{2}$/.test(expVal)) {
                $("#lblExtendAlert").text(RideNowMessages.paymentCardExpiryFormat).removeClass("d-none");
                return;
            }
            if (!/^\d{3,4}$/.test(cvvVal)) {
                $("#lblExtendAlert").text(RideNowMessages.paymentCvvFormat).removeClass("d-none");
                return;
            }
        }

        $("#btnConfirmExtend").prop("disabled", true);
        $("#lblBtnConfirmExtend").text("Settling & extending...");

        ApiClient.post("/api/booking/" + bookingId + "/extend", {
            newReturnTimestamp: newDate.toISOString(),
            idempotencyKey: extendIdempotencyKey,
            gateway: gateway,
            upiId: gateway === "UPI" ? upiVal : null,
            cardNumber: gateway === "Card" ? cardVal : null,
            cardExpiry: gateway === "Card" ? expVal : null,
            cardCvv: gateway === "Card" ? cvvVal : null
        }).done(function (res) {
            $("#btnConfirmExtend").prop("disabled", false);
            $("#lblBtnConfirmExtend").text("Pay Difference & Extend");

            if (res && res.success) {
                extendWindow.close();
                RideNowCommon.showToast(res.message || RideNowMessages.bookingExtendedSuccess, "success");
                loadMyBookings();

                if (window.Swal) {
                    Swal.fire({
                        title: "Extension Confirmed & GST Invoice Updated",
                        text: "Your additional rental payment was processed and your updated Rule 46 GST Tax Invoice is ready.",
                        icon: "success",
                        showCancelButton: true,
                        confirmButtonText: "View Updated Invoice",
                        cancelButtonText: "Stay on My Bookings"
                    }).then(function (choice) {
                        if (choice.isConfirmed) {
                            window.location.href = "/Booking/Receipt/" + bookingId;
                        }
                    });
                }
            }
        }).fail(function (jqxhr) {
            $("#btnConfirmExtend").prop("disabled", false);
            $("#lblBtnConfirmExtend").text("Pay Difference & Extend");
            $("#lblExtendAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function openReviewModal(bookingid, vehicleid) {
        $("#lblReviewModalAlert").addClass("d-none").text("");
        $("#txtReviewBookingId").val(String(bookingid));
        $("#txtReviewVehicleId").val(String(vehicleid));
        $("#txtReviewComment").val("");
        if (ratingCombo) {
            ratingCombo.value("5");
        }
        reviewWindow.center().open();
    }

    function submitReview() {
        $("#lblReviewModalAlert").addClass("d-none").text("");
        var bId = parseInt($("#txtReviewBookingId").val(), 10) || 0;
        var vId = parseInt($("#txtReviewVehicleId").val(), 10) || 0;
        var ratingVal = ratingCombo ? parseInt(ratingCombo.value(), 10) : 5;
        var commentText = $.trim($("#txtReviewComment").val());

        if (commentText.length < 5) {
            $("#lblReviewModalAlert").text(RideNowMessages.validationSummaryError).removeClass("d-none");
            return;
        }

        ApiClient.post("/api/review", {
            cBookingId: bId,
            cVehicleId: vId,
            cRating: ratingVal,
            cComment: commentText
        }).done(function (res) {
            if (res && res.success) {
                reviewWindow.close();
                RideNowCommon.showToast(res.message || RideNowMessages.reviewSubmittedSuccess, "success");
                loadMyBookings();
            }
        }).fail(function (jqxhr) {
            $("#lblReviewModalAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function bindEvents() {
        $("#lstMyBookingCards").on("click", ".btn-cancel-booking", function () {
            promptCancelBooking($(this).data("id"), $(this).data("ref"));
        });

        $("#lstMyBookingCards").on("click", ".btn-open-extend", function () {
            openExtendModal(parseInt($(this).attr("data-id"), 10));
        });

        $("#lstMyBookingCards").on("click", ".btn-open-review", function () {
            openReviewModal($(this).data("id"), $(this).data("vid"));
        });

        $(document).on("change", ".rdo-ext-gateway", function () {
            var gw = $(".rdo-ext-gateway:checked").val();
            $("#pnlExtGatewayUpi, #pnlExtGatewayCard, #pnlExtGatewayWallet").addClass("d-none");
            if (gw === "Card") {
                $("#pnlExtGatewayCard").removeClass("d-none");
            } else if (gw === "Wallet") {
                $("#pnlExtGatewayWallet").removeClass("d-none");
            } else {
                $("#pnlExtGatewayUpi").removeClass("d-none");
            }
        });

        $("#btnCancelExtendModal").on("click", function () { extendWindow.close(); });
        $("#btnConfirmExtend").on("click", function () { submitExtendBooking(); });

        $("#btnCancelReviewModal").on("click", function () { reviewWindow.close(); });
        $("#btnSaveReview").on("click", function () { submitReview(); });

        $("#btnPrevMyBookings").on("click", function () {
            if (currentPage > 1) {
                currentPage--;
                loadMyBookings();
            }
        });

        $("#btnNextMyBookings").on("click", function () {
            currentPage++;
            loadMyBookings();
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        loadMyBookings: loadMyBookings,
        recalculateExtensionQuote: recalculateExtensionQuote
    };
})();