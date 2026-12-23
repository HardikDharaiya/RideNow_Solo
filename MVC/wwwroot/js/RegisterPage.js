var RegisterPage = (function () {
    var dobPicker = null;
    var expiryPicker = null;
    var cooldownTimer = null;
    var otpVerified = false;

    function initKendoPickers() {
        var today = new Date();
        var maxDob = new Date(today.getFullYear() - 21, today.getMonth(), today.getDate());
        var defaultDob = new Date(today.getFullYear() - 25, 5, 15);
        var defaultExpiry = new Date(today.getFullYear() + 8, today.getMonth(), today.getDate());

        if ($.fn.kendoDatePicker) {
            dobPicker = $("#txtDateOfBirth").kendoDatePicker({
                format: "yyyy-MM-dd",
                max: maxDob,
                value: defaultDob
            }).data("kendoDatePicker");

            expiryPicker = $("#txtLicenseExpiry").kendoDatePicker({
                format: "yyyy-MM-dd",
                min: today,
                value: defaultExpiry
            }).data("kendoDatePicker");
        }
    }

    function initValidation() {
        $.validator.addMethod("indianMobileRegex", function (value, element) {
            return this.optional(element) || /^[6-9]\d{9}$/.test(value);
        }, RideNowMessages.formatMobileNumber);

        $.validator.addMethod("indianLicenseRegex", function (value, element) {
            if (!value) {
                return true;
            }
            var normalized = value.toUpperCase().replace(/[\s\-]/g, "");
            return /^[A-Z]{2}[0-9]{2}[0-9]{11}$/.test(normalized);
        }, RideNowMessages.formatDrivingLicense);

        $.validator.addMethod("strongPasswordRegex", function (value, element) {
            return this.optional(element) || /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,64}$/.test(value);
        }, RideNowMessages.formatPassword);

        $.validator.addMethod("sixDigitOtpRegex", function (value, element) {
            return this.optional(element) || /^\d{6}$/.test($.trim(value));
        }, RideNowMessages.otpFormatRequired);

        $("#frmRegister").validate({
            errorElement: "label",
            errorClass: "error",
            rules: {
                txtFullName: {
                    required: true,
                    minlength: 2,
                    maxlength: 100
                },
                txtEmail: {
                    required: true,
                    email: true,
                    minlength: 5,
                    maxlength: 150
                },
                txtRegOtp: {
                    required: true,
                    sixDigitOtpRegex: true
                },
                txtMobile: {
                    required: true,
                    indianMobileRegex: true
                },
                txtDrivingLicense: {
                    indianLicenseRegex: true
                },
                txtPassword: {
                    required: true,
                    strongPasswordRegex: true
                },
                txtConfirmPassword: {
                    required: true,
                    equalTo: "#txtPassword"
                }
            },
            messages: {
                txtFullName: {
                    required: RideNowMessages.requiredFullName,
                    minlength: RideNowMessages.lengthFullName,
                    maxlength: RideNowMessages.lengthFullName
                },
                txtEmail: {
                    required: RideNowMessages.requiredEmailAddress,
                    email: RideNowMessages.formatEmailAddress,
                    minlength: RideNowMessages.lengthEmailAddress,
                    maxlength: RideNowMessages.lengthEmailAddress
                },
                txtRegOtp: {
                    required: RideNowMessages.otpFormatRequired,
                    sixDigitOtpRegex: RideNowMessages.otpFormatRequired
                },
                txtMobile: {
                    required: RideNowMessages.requiredMobileNumber,
                    indianMobileRegex: RideNowMessages.formatMobileNumber
                },
                txtDrivingLicense: {
                    indianLicenseRegex: RideNowMessages.formatDrivingLicense
                },
                txtPassword: {
                    required: RideNowMessages.requiredPassword,
                    strongPasswordRegex: RideNowMessages.formatPassword
                },
                txtConfirmPassword: {
                    required: RideNowMessages.requiredPassword,
                    equalTo: RideNowMessages.passwordConfirmMismatch
                }
            }
        });
    }

    function clearAlerts() {
        $("#lblRegisterAlert").addClass("d-none").text("");
        $("#lblRegisterSuccess").addClass("d-none").text("");
    }

    function startResendCooldown(seconds) {
        if (cooldownTimer) {
            window.clearInterval(cooldownTimer);
        }

        var remaining = seconds;
        $("#btnSendRegOtp").prop("disabled", true);
        $("#lblRegOtpTimer").removeClass("d-none").text("You can request a new code in " + remaining + " seconds.");

        cooldownTimer = window.setInterval(function () {
            remaining--;
            if (remaining <= 0) {
                window.clearInterval(cooldownTimer);
                cooldownTimer = null;
                $("#btnSendRegOtp").prop("disabled", false);
                $("#lblBtnSendRegOtp").text("Resend OTP");
                $("#lblRegOtpTimer").addClass("d-none").text("");
            } else {
                $("#lblRegOtpTimer").text("You can request a new code in " + remaining + " seconds.");
            }
        }, 1000);
    }

    function sendRegistrationOtp() {
        clearAlerts();
        otpVerified = false;
        $("#lblRegOtpVerifiedBadge").addClass("d-none");

        var emailInput = $("#txtEmail");
        if (!emailInput.valid()) {
            return;
        }

        var emailVal = $.trim(emailInput.val()).toLowerCase();
        $("#btnSendRegOtp").prop("disabled", true);
        $("#lblBtnSendRegOtp").text("Sending...");

        ApiClient.post("/api/auth/send-otp", {
            email: emailVal,
            purpose: "SignUp"
        }).done(function (response) {
            if (response && response.success) {
                var msg = response.message || RideNowMessages.otpSentSuccess;
                $("#lblRegisterSuccess").text(msg).removeClass("d-none");
                RideNowCommon.showToast(msg, "success");
                $("#lblBtnSendRegOtp").text("OTP Sent");
                startResendCooldown(45);
                $("#txtRegOtp").trigger("focus");
            } else {
                $("#lblRegisterAlert").text((response && response.message) ? response.message : RideNowMessages.unexpectedServerCondition).removeClass("d-none");
                $("#btnSendRegOtp").prop("disabled", false);
                $("#lblBtnSendRegOtp").text("Send 6-digit OTP");
            }
        }).fail(function (jqxhr) {
            $("#lblRegisterAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
            $("#btnSendRegOtp").prop("disabled", false);
            $("#lblBtnSendRegOtp").text("Send 6-digit OTP");
        });
    }

    function verifyRegistrationOtp() {
        clearAlerts();

        var emailOk = $("#txtEmail").valid();
        var otpOk = $("#txtRegOtp").valid();
        if (!emailOk || !otpOk) {
            return;
        }

        var emailVal = $.trim($("#txtEmail").val()).toLowerCase();
        var otpVal = $.trim($("#txtRegOtp").val());

        $("#btnVerifyRegOtp").prop("disabled", true);
        $("#lblBtnVerifyRegOtp").text("Verifying...");

        ApiClient.post("/api/auth/verify-otp", {
            email: emailVal,
            purpose: "SignUp",
            otpCode: otpVal
        }).done(function (response) {
            $("#btnVerifyRegOtp").prop("disabled", false);
            $("#lblBtnVerifyRegOtp").text("Verify code");

            if (response && response.success) {
                otpVerified = true;
                $("#lblRegOtpVerifiedBadge").removeClass("d-none");
                $("#lblRegisterSuccess").text(response.message || RideNowMessages.otpVerifiedSuccess).removeClass("d-none");
                RideNowCommon.showToast(response.message || RideNowMessages.otpVerifiedSuccess, "success");
            } else {
                otpVerified = false;
                $("#lblRegisterAlert").text((response && response.message) ? response.message : RideNowMessages.otpMismatchOrExpired).removeClass("d-none");
            }
        }).fail(function (jqxhr) {
            otpVerified = false;
            $("#btnVerifyRegOtp").prop("disabled", false);
            $("#lblBtnVerifyRegOtp").text("Verify code");
            $("#lblRegisterAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function bindEvents() {
        $("#btnSendRegOtp").on("click", function () {
            sendRegistrationOtp();
        });

        $("#btnVerifyRegOtp").on("click", function () {
            verifyRegistrationOtp();
        });

        $("#txtEmail").on("input", function () {
            if (otpVerified) {
                otpVerified = false;
                $("#lblRegOtpVerifiedBadge").addClass("d-none");
            }
        });

        $("#btnRegister").on("click", function () {
            submitRegistration();
        });
    }

    function formatIsoDate(dateval, fallbacktext) {
        if (dateval instanceof Date && !isNaN(dateval.getTime())) {
            return kendo.toString(dateval, "yyyy-MM-dd");
        }
        return fallbacktext ? $.trim(fallbacktext) : null;
    }

    function submitRegistration() {
        clearAlerts();

        if (!$("#frmRegister").valid()) {
            return;
        }

        var rawLicense = $.trim($("#txtDrivingLicense").val()).toUpperCase().replace(/[\s\-]/g, "");
        var dobStr = formatIsoDate(dobPicker ? dobPicker.value() : null, $("#txtDateOfBirth").val());
        var expStr = formatIsoDate(expiryPicker ? expiryPicker.value() : null, $("#txtLicenseExpiry").val());

        var payload = {
            fullName: $.trim($("#txtFullName").val()),
            email: $.trim($("#txtEmail").val()).toLowerCase(),
            mobile: $.trim($("#txtMobile").val()),
            dateOfBirth: dobStr || null,
            drivingLicenseNumber: rawLicense || null,
            licenseExpiry: expStr || null,
            address: $.trim($("#txtAddress").val()) || null,
            password: $("#txtPassword").val(),
            confirmPassword: $("#txtConfirmPassword").val(),
            otpCode: $.trim($("#txtRegOtp").val())
        };

        $("#btnRegister").prop("disabled", true);
        $("#lblBtnRegisterText").text("Creating account...");

        ApiClient.post("/api/auth/register", payload).done(function (response) {
            if (response && response.success && response.data) {
                ApiClient.saveAuthSession(response.data);
                RideNowCommon.hydrateNavbarIdentity();
                RideNowCommon.showToast(response.message || RideNowMessages.registerSuccess, "success");

                window.setTimeout(function () {
                    window.location.href = "/Catalog/Index";
                }, 400);
            } else {
                var msg = (response && response.message) ? response.message : RideNowMessages.validationSummaryError;
                $("#lblRegisterAlert").text(msg).removeClass("d-none");
                $("#btnRegister").prop("disabled", false);
                $("#lblBtnRegisterText").text("Create account and continue");
            }
        }).fail(function (jqxhr) {
            var errorMsg = ApiClient.extractErrorMessage(jqxhr);
            $("#lblRegisterAlert").text(errorMsg).removeClass("d-none");
            $("#btnRegister").prop("disabled", false);
            $("#lblBtnRegisterText").text("Create account and continue");
        });
    }

    $(function () {
        initKendoPickers();
        initValidation();
        bindEvents();
    });

    return {
        sendRegistrationOtp: sendRegistrationOtp,
        verifyRegistrationOtp: verifyRegistrationOtp,
        submitRegistration: submitRegistration
    };
})();