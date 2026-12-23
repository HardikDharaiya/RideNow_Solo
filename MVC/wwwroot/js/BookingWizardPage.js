var BookingWizardPage = (function () {
    var vehicleId = 1;
    var currentVehicle = null;
    var pickupPicker = null;
    var returnPicker = null;
    var pickupHubWidget = null;
    var returnLocationCombo = null;
    var dobPicker = null;
    var licenseExpiryPicker = null;
    var createdBooking = null;
    var holdExpiresAt = null;
    var holdInterval = null;
    var idempotencyKey = "";

    function initWizard() {
        if (!RideNowCommon.enforceClientRoleGuard(null)) {
            return;
        }

        var params = new URLSearchParams(window.location.search);
        vehicleId = parseInt(params.get("vehicleId") || "1", 10) || 1;
        var paramPickup = params.get("pickupUtc");
        var paramReturn = params.get("returnUtc");
        var paramTier = params.get("rentalType") || "Daily";
        var paramPromo = params.get("promoCode") || "";

        var now = new Date();
        var defaultPickup = paramPickup ? new Date(paramPickup) : new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1, 10, 0, 0);
        var defaultReturn = paramReturn ? new Date(paramReturn) : new Date(now.getFullYear(), now.getMonth(), now.getDate() + 3, 10, 0, 0);

        $(".rdo-wiz-tier").prop("checked", false);
        $('.rdo-wiz-tier[value="' + paramTier + '"]').prop("checked", true);
        if ($(".rdo-wiz-tier:checked").length === 0) {
            $("#rdoWizDaily").prop("checked", true);
        }

        if (paramPromo) {
            $("#txtWizPromoCode").val(paramPromo.toUpperCase());
        }

        if ($.fn.kendoDateTimePicker) {
            pickupPicker = $("#txtWizPickup").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                min: now,
                value: defaultPickup,
                change: function () {
                    refreshQuote();
                }
            }).data("kendoDateTimePicker");

            returnPicker = $("#txtWizReturn").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                min: defaultPickup,
                value: defaultReturn,
                change: function () {
                    refreshQuote();
                }
            }).data("kendoDateTimePicker");
        }

        pickupHubWidget = $("#clpWizPickupHub").kendoCityLocationPicker({
            cityPlaceholder: "Select Gujarat city",
            locationPlaceholder: "Select pickup hub"
        }).data("kendoCityLocationPicker");

        returnLocationCombo = $("#cmbWizReturnLocation").kendoDropDownList({
            optionLabel: "Same as pickup hub",
            dataTextField: "cLocationName",
            dataValueField: "cLocationId",
            dataSource: []
        }).data("kendoDropDownList");

        if ($.fn.kendoDatePicker) {
            var maxDob = new Date(now.getFullYear() - 21, now.getMonth(), now.getDate());
            dobPicker = $("#txtWizDob").kendoDatePicker({
                format: "yyyy-MM-dd",
                max: maxDob
            }).data("kendoDatePicker");

            licenseExpiryPicker = $("#txtWizLicenseExpiry").kendoDatePicker({
                format: "yyyy-MM-dd",
                min: now
            }).data("kendoDatePicker");
        }

        idempotencyKey = "IDEMP-" + Date.now() + "-" + Math.floor(Math.random() * 90000 + 10000);

        initValidation();
        loadLocationsForDropoff();
        loadVehicleAndProfile();
    }

    function initValidation() {
        $.validator.addMethod("indianMobileRegex", function (value, element) {
            return this.optional(element) || /^[6-9]\d{9}$/.test(value);
        }, RideNowMessages.formatMobileNumber);

        $.validator.addMethod("indianLicenseRegex", function (value, element) {
            if (!value) {
                return false;
            }
            var normalized = value.toUpperCase().replace(/[\s\-]/g, "");
            return /^[A-Z]{2}[0-9]{2}[0-9]{11}$/.test(normalized);
        }, RideNowMessages.formatDrivingLicense);

        $("#frmWizardStep3").validate({
            errorElement: "label",
            errorClass: "error",
            rules: {
                txtWizDriverName: {
                    required: true,
                    minlength: 2,
                    maxlength: 100
                },
                txtWizDriverMobile: {
                    required: true,
                    indianMobileRegex: true
                },
                txtWizLicenseNumber: {
                    required: true,
                    indianLicenseRegex: true
                }
            },
            messages: {
                txtWizDriverName: {
                    required: RideNowMessages.requiredFullName,
                    minlength: RideNowMessages.lengthFullName,
                    maxlength: RideNowMessages.lengthFullName
                },
                txtWizDriverMobile: {
                    required: RideNowMessages.requiredMobileNumber,
                    indianMobileRegex: RideNowMessages.formatMobileNumber
                },
                txtWizLicenseNumber: {
                    required: RideNowMessages.formatDrivingLicense,
                    indianLicenseRegex: RideNowMessages.formatDrivingLicense
                }
            }
        });
    }

    function loadLocationsForDropoff() {
        ApiClient.get("/api/location").done(function (res) {
            if (res && res.success && Array.isArray(res.data) && returnLocationCombo) {
                returnLocationCombo.dataSource.data(res.data);
            }
        });
    }

    function loadVehicleAndProfile() {
        ApiClient.get("/api/vehicle/" + vehicleId).done(function (res) {
            if (res && res.success && res.data) {
                currentVehicle = res.data;
                $("#lblSummaryCategory").text(currentVehicle.categoryName || "Fleet");
                $("#lblSummaryPlate").text(currentVehicle.cRegistrationNumber || "GJ-05");
                $("#lblSummaryVehicleTitle").text((currentVehicle.cBrand || "") + " " + (currentVehicle.cModelName || ""));
                $("#lblSummaryHubText").text((currentVehicle.locationName || "") + " (" + (currentVehicle.city || "Gujarat") + ")");

                var rawImg = currentVehicle.cPrimaryImage || "/assets/vehicles/placeholder-car.svg";
                var fullImg = rawImg.indexOf("/uploads/") === 0 ? ApiClient.buildUrl(rawImg) : rawImg;
                $("#imgSummaryVehicle").attr("src", fullImg);

                if (pickupHubWidget) {
                    pickupHubWidget.setValues(currentVehicle.city || "Surat", currentVehicle.cLocationId || 1);
                }
                if (returnLocationCombo) {
                    returnLocationCombo.value(String(currentVehicle.cLocationId || 1));
                }

                refreshQuote();
            }
        });

        ApiClient.get("/api/profile").done(function (profRes) {
            if (profRes && profRes.success && profRes.data) {
                var u = profRes.data;
                $("#txtWizDriverName").val(u.cFullName || "");
                $("#txtWizDriverMobile").val(u.cMobile || "");
                $("#txtWizLicenseNumber").val(u.cDrivingLicenseNumber || "GJ0520180012345");

                if (u.cDateOfBirth && dobPicker) {
                    dobPicker.value(new Date(u.cDateOfBirth));
                } else if (dobPicker) {
                    dobPicker.value(new Date(1997, 5, 15));
                }

                if (u.cLicenseExpiry && licenseExpiryPicker) {
                    licenseExpiryPicker.value(new Date(u.cLicenseExpiry));
                } else if (licenseExpiryPicker) {
                    licenseExpiryPicker.value(new Date(2034, 5, 15));
                }
            }
        });
    }

    function getSelectedExtras() {
        var totalExtras = 0;
        var items = [];
        $(".chk-wiz-extra:checked").each(function () {
            var price = parseFloat($(this).attr("data-price")) || 0;
            var name = $(this).attr("data-name") || "Extra";
            totalExtras += price;
            items.push({ name: name, price: price });
        });
        return {
            total: totalExtras,
            json: JSON.stringify(items)
        };
    }

    function refreshQuote() {
        $("#lblWizardAlert").addClass("d-none").text("");
        var pickupDate = pickupPicker ? pickupPicker.value() : new Date(Date.now() + 86400000);
        var returnDate = returnPicker ? returnPicker.value() : new Date(Date.now() + 259200000);

        if (!(pickupDate instanceof Date) || !(returnDate instanceof Date) || returnDate <= pickupDate) {
            $("#lblWizardAlert").text(RideNowMessages.bookingDatesOutOfOrder).removeClass("d-none");
            return;
        }

        var tier = $(".rdo-wiz-tier:checked").val() || "Daily";
        var promo = $.trim($("#txtWizPromoCode").val()).toUpperCase() || null;
        var extras = getSelectedExtras();

        ApiClient.post("/api/pricing/quote", {
            vehicleId: vehicleId,
            pickupTimestamp: pickupDate.toISOString(),
            returnTimestamp: returnDate.toISOString(),
            rentalType: tier,
            promoCode: promo,
            extrasAmount: extras.total
        }).done(function (res) {
            if (res && res.success && res.data) {
                var q = res.data;
                $("#lblSumDuration").text(q.cDurationDays + " day(s) (" + q.cDurationHours + " hrs)");
                $("#lblSumMult").text(Number(q.cAppliedMultiplier || 1).toFixed(2) + "x");
                $("#lblSumBase").text(RideNowCommon.formatInr(q.cAdjustedBaseRate));
                $("#lblSumExtras").text(RideNowCommon.formatInr(q.cExtrasAmount));
                $("#lblSumDiscount").text("- " + RideNowCommon.formatInr(q.cDiscountAmount));
                $("#lblSumGst").text(RideNowCommon.formatInr(q.cGstAmount));
                $("#lblSumDeposit").text(RideNowCommon.formatInr(q.cDepositAmount));
                $("#lblSumGrandTotal").text(RideNowCommon.formatInr(q.cTotalAmount));
            }
        }).fail(function (jqxhr) {
            $("#lblWizardAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function switchToStep(stepnumber) {
        $("#lblWizardAlert").addClass("d-none").text("");

        $("#pnlWizardStep1, #pnlWizardStep2, #pnlWizardStep3, #pnlWizardStep4").addClass("d-none");
        $("#tbctrStep1Indicator, #tbctrStep2Indicator, #tbctrStep3Indicator, #tbctrStep4Indicator")
            .removeClass("active")
            .attr("aria-selected", "false");

        var activePanel = $("#pnlWizardStep" + stepnumber).removeClass("d-none");
        $("#tbctrStep" + stepnumber + "Indicator").addClass("active").attr("aria-selected", "true");

        if (window.RideNowAnimations) {
            RideNowAnimations.animateStepTransition(activePanel[0]);
        }
    }

    function startHoldCountdown(expiresatiso) {
        if (holdInterval) {
            window.clearInterval(holdInterval);
        }
        holdExpiresAt = new Date(expiresatiso);
        $("#lblHoldTimerBanner").removeClass("d-none");

        holdInterval = window.setInterval(function () {
            var remainingSec = Math.max(0, Math.floor((holdExpiresAt.getTime() - Date.now()) / 1000));
            var mins = String(Math.floor(remainingSec / 60)).padStart(2, "0");
            var secs = String(remainingSec % 60).padStart(2, "0");
            $("#lblHoldCountdown").text(mins + ":" + secs);

            if (remainingSec <= 0) {
                window.clearInterval(holdInterval);
                $("#lblWizardAlert").text("Your 10-minute checkout hold has expired. Please re-confirm your dates.").removeClass("d-none");
            }
        }, 1000);
    }

    function createBookingAndProceedToStep4() {
        $("#lblWizardAlert").addClass("d-none").text("");

        if (!$("#frmWizardStep3").valid()) {
            return;
        }

        var pickupDate = pickupPicker ? pickupPicker.value() : null;
        var returnDate = returnPicker ? returnPicker.value() : null;
        if (!(pickupDate instanceof Date) || !(returnDate instanceof Date) || returnDate <= pickupDate) {
            $("#lblWizardAlert").text(RideNowMessages.bookingDatesOutOfOrder).removeClass("d-none");
            return;
        }

        var dobDate = dobPicker ? dobPicker.value() : new Date(1997, 5, 15);
        var expDate = licenseExpiryPicker ? licenseExpiryPicker.value() : new Date(2034, 5, 15);
        var rawLicense = $.trim($("#txtWizLicenseNumber").val()).toUpperCase().replace(/[\s\-]/g, "");

        var profilePayload = {
            fullName: $.trim($("#txtWizDriverName").val()),
            mobile: $.trim($("#txtWizDriverMobile").val()),
            dateOfBirth: dobDate instanceof Date ? kendo.toString(dobDate, "yyyy-MM-dd") : "1997-06-15",
            drivingLicenseNumber: rawLicense,
            licenseExpiry: expDate instanceof Date ? kendo.toString(expDate, "yyyy-MM-dd") : "2034-06-15",
            address: "Gujarat Verified Driver"
        };

        $("#btnLockHoldAndProceedStep4").prop("disabled", true);
        $("#lblBtnHoldAndCreate").text("Reserving slot & locking 10-min hold...");

        ApiClient.put("/api/profile", profilePayload).always(function () {
            var pickupLocId = (pickupHubWidget && pickupHubWidget.getLocationId())
                ? pickupHubWidget.getLocationId()
                : (currentVehicle ? currentVehicle.cLocationId : 1);
            var returnLocId = (returnLocationCombo && returnLocationCombo.value())
                ? parseInt(returnLocationCombo.value(), 10)
                : pickupLocId;

            var extras = getSelectedExtras();
            var bookingPayload = {
                vehicleId: vehicleId,
                pickupLocationId: pickupLocId,
                returnLocationId: returnLocId || pickupLocId,
                rentalType: $(".rdo-wiz-tier:checked").val() || "Daily",
                pickupTimestamp: pickupDate.toISOString(),
                returnTimestamp: returnDate.toISOString(),
                promoCode: $.trim($("#txtWizPromoCode").val()).toUpperCase() || null,
                extrasAmount: extras.total,
                extrasJson: extras.json
            };

            ApiClient.post("/api/booking", bookingPayload).done(function (res) {
                $("#btnLockHoldAndProceedStep4").prop("disabled", false);
                $("#lblBtnHoldAndCreate").text("Acquire 10-Min Hold & Proceed to Payment");

                if (res && res.success && res.data) {
                    createdBooking = res.data;
                    $("#lblCreatedBookingRef").text(createdBooking.cBookingReference || ("Booking #" + createdBooking.cBookingId));
                    $("#lblSumGrandTotal").text(RideNowCommon.formatInr(createdBooking.cTotalAmount));
                    startHoldCountdown(new Date(Date.now() + 600000).toISOString());
                    RideNowCommon.showToast(res.message || RideNowMessages.bookingHoldAcquired, "success");
                    switchToStep(4);
                } else {
                    var msg = (res && res.message) ? res.message : RideNowMessages.bookingSlotUnavailable;
                    $("#lblWizardAlert").text(msg).removeClass("d-none");
                }
            }).fail(function (jqxhr) {
                $("#btnLockHoldAndProceedStep4").prop("disabled", false);
                $("#lblBtnHoldAndCreate").text("Acquire 10-Min Hold & Proceed to Payment");
                $("#lblWizardAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
            });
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

    function submitPayment() {
        $("#lblWizardAlert").addClass("d-none").text("");
        if (!createdBooking || !createdBooking.cBookingId) {
            $("#lblWizardAlert").text(RideNowMessages.validationSummaryError).removeClass("d-none");
            return;
        }

        var gateway = $(".rdo-gateway-choice:checked").val() || "UPI";
        var upiVal = $.trim($("#txtUpiId").val());
        var cardVal = $.trim($("#txtCardNumber").val()).replace(/\s+/g, "");
        var expVal = $.trim($("#txtCardExpiry").val());
        var cvvVal = $.trim($("#txtCardCvv").val());

        if (gateway === "UPI" && !/^[\w.\-]+@[\w.\-]+$/.test(upiVal)) {
            $("#lblWizardAlert").text(RideNowMessages.paymentUpiFormat).removeClass("d-none");
            return;
        }

        if (gateway === "Card") {
            if (!passesLuhnCheck(cardVal)) {
                $("#lblWizardAlert").text(RideNowMessages.paymentCardNumberFormat).removeClass("d-none");
                return;
            }
            if (!/^(0[1-9]|1[0-2])\/\d{2}$/.test(expVal)) {
                $("#lblWizardAlert").text(RideNowMessages.paymentCardExpiryFormat).removeClass("d-none");
                return;
            }
            if (!/^\d{3,4}$/.test(cvvVal)) {
                $("#lblWizardAlert").text(RideNowMessages.paymentCvvFormat).removeClass("d-none");
                return;
            }
        }

        $("#btnCompletePayment").prop("disabled", true);
        $("#lblBtnCompletePayment").text("Processing payment...");

        ApiClient.post("/api/payment/process", {
            bookingId: createdBooking.cBookingId,
            idempotencyKey: idempotencyKey,
            gateway: gateway,
            upiId: gateway === "UPI" ? upiVal : null,
            cardNumber: gateway === "Card" ? cardVal : null,
            cardExpiry: gateway === "Card" ? expVal : null,
            cardCvv: gateway === "Card" ? cvvVal : null,
            cardHolderName: $.trim($("#txtWizDriverName").val())
        }).done(function (res) {
            if (res && res.success) {
                RideNowCommon.showToast(res.message || RideNowMessages.bookingConfirmedSuccess, "success");
                window.setTimeout(function () {
                    window.location.href = "/Booking/Receipt/" + createdBooking.cBookingId;
                }, 350);
            } else {
                $("#btnCompletePayment").prop("disabled", false);
                $("#lblBtnCompletePayment").text("Confirm Payment & Generate GST Receipt");
                $("#lblWizardAlert").text((res && res.message) ? res.message : RideNowMessages.validationSummaryError).removeClass("d-none");
            }
        }).fail(function (jqxhr) {
            $("#btnCompletePayment").prop("disabled", false);
            $("#lblBtnCompletePayment").text("Confirm Payment & Generate GST Receipt");
            $("#lblWizardAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function bindEvents() {
        $(".rdo-wiz-tier, .chk-wiz-extra").on("change", function () {
            refreshQuote();
        });

        $("#btnApplyWizPromo").on("click", function () {
            refreshQuote();
        });

        $("#btnNextToStep2").on("click", function () {
            var pickupDate = pickupPicker ? pickupPicker.value() : null;
            var returnDate = returnPicker ? returnPicker.value() : null;
            if (!(pickupDate instanceof Date) || !(returnDate instanceof Date) || returnDate <= pickupDate) {
                $("#lblWizardAlert").text(RideNowMessages.bookingDatesOutOfOrder).removeClass("d-none");
                return;
            }
            switchToStep(2);
        });

        $("#btnBackToStep1").on("click", function () { switchToStep(1); });
        $("#btnNextToStep3").on("click", function () { switchToStep(3); });
        $("#btnBackToStep2").on("click", function () { switchToStep(2); });

        $("#btnLockHoldAndProceedStep4").on("click", function () {
            createBookingAndProceedToStep4();
        });

        $(".rdo-gateway-choice").on("change", function () {
            var gw = $(".rdo-gateway-choice:checked").val();
            $("#pnlGatewayUpi, #pnlGatewayCard, #pnlGatewayWallet").addClass("d-none");
            if (gw === "Card") {
                $("#pnlGatewayCard").removeClass("d-none");
            } else if (gw === "Wallet") {
                $("#pnlGatewayWallet").removeClass("d-none");
            } else {
                $("#pnlGatewayUpi").removeClass("d-none");
            }
        });

        $("#btnCompletePayment").on("click", function () {
            submitPayment();
        });
    }

    $(function () {
        initWizard();
        bindEvents();
    });

    return {
        passesLuhnCheck: passesLuhnCheck
    };
})();