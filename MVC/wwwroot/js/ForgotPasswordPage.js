var ForgotPasswordPage = (function () {
    var cooldownTimer = null;
    var otpVerified = false;

    function initValidation() {
        $.validator.addMethod("sixDigitOtpRegex", function (value, element) {
            return this.optional(element) || /^\d{6}$/.test($.trim(value));
        }, RideNowMessages.otpFormatRequired);

        $.validator.addMethod("strongPasswordRegex", function (value, element) {
            return this.optional(element) || /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,64}$/.test(value);
        }, RideNowMessages.formatPassword);

        $("#frmForgotPassword").validate({
            errorElement: "label",
            errorClass: "error",
            rules: {
                txtForgotEmail: {
                    required: true,
                    email: true,
                    minlength: 5,
                    maxlength: 150
                },
                txtForgotOtp: {
                    required: true,
                    sixDigitOtpRegex: true
                },
                txtForgotNewPassword: {
                    required: true,
                    strongPasswordRegex: true
                },
                txtForgotConfirmPassword: {
                    required: true,
                    equalTo: "#txtForgotNewPassword"
                }
            },
            messages: {
                txtForgotEmail: {
                    required: RideNowMessages.requiredEmailAddress,
                    email: RideNowMessages.formatEmailAddress,
                    minlength: RideNowMessages.lengthEmailAddress,
                    maxlength: RideNowMessages.lengthEmailAddress
                },
                txtForgotOtp: {
                    required: RideNowMessages.otpFormatRequired,
                    sixDigitOtpRegex: RideNowMessages.otpFormatRequired
                },
                txtForgotNewPassword: {
                    required: RideNowMessages.requiredPassword,
                    strongPasswordRegex: RideNowMessages.formatPassword
                },
                txtForgotConfirmPassword: {
                    required: RideNowMessages.requiredPassword,
                    equalTo: RideNowMessages.passwordConfirmMismatch
                }
            }
        });
    }

    function clearMessages() {
        $("#lblForgotAlert").addClass("d-none").text("");
        $("#lblForgotSuccess").addClass("d-none").text("");
    }

    function startResendCooldown(seconds) {
        if (cooldownTimer) {
            window.clearInterval(cooldownTimer);
        }

        var remaining = seconds;
        $("#btnSendForgotOtp").prop("disabled", true);
        $("#lblForgotOtpTimer").removeClass("d-none").text("You can request a new code in " + remaining + " seconds.");

        cooldownTimer = window.setInterval(function () {
            remaining--;
            if (remaining <= 0) {
                window.clearInterval(cooldownTimer);
                cooldownTimer = null;
                $("#btnSendForgotOtp").prop("disabled", false);
                $("#lblBtnSendForgotOtp").text("Resend OTP");
                $("#lblForgotOtpTimer").addClass("d-none").text("");
            } else {
                $("#lblForgotOtpTimer").text("You can request a new code in " + remaining + " seconds.");
            }
        }, 1000);
    }

    function sendForgotOtp() {
        clearMessages();
        otpVerified = false;
        $("#lblForgotOtpVerifiedBadge").addClass("d-none");

        var emailInput = $("#txtForgotEmail");
        if (!emailInput.valid()) {
            return;
        }

        var emailVal = $.trim(emailInput.val()).toLowerCase();
        $("#btnSendForgotOtp").prop("disabled", true);
        $("#lblBtnSendForgotOtp").text("Sending...");

        ApiClient.post("/api/auth/send-otp", {
            email: emailVal,
            purpose: "ForgotPassword"
        }).done(function (response) {
            if (response && response.success) {
                var msg = response.message || RideNowMessages.otpSentSuccess;
                $("#lblForgotSuccess").text(msg).removeClass("d-none");
                RideNowCommon.showToast(msg, "success");
                $("#lblBtnSendForgotOtp").text("OTP Sent");
                startResendCooldown(45);
                $("#txtForgotOtp").trigger("focus");
            } else {
                $("#lblForgotAlert").text((response && response.message) ? response.message : RideNowMessages.unexpectedServerCondition).removeClass("d-none");
                $("#btnSendForgotOtp").prop("disabled", false);
                $("#lblBtnSendForgotOtp").text("Send OTP");
            }
        }).fail(function (jqxhr) {
            $("#lblForgotAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
            $("#btnSendForgotOtp").prop("disabled", false);
            $("#lblBtnSendForgotOtp").text("Send OTP");
        });
    }

    function verifyForgotOtp() {
        clearMessages();

        var emailValid = $("#txtForgotEmail").valid();
        var otpValid = $("#txtForgotOtp").valid();
        if (!emailValid || !otpValid) {
            return;
        }

        var emailVal = $.trim($("#txtForgotEmail").val()).toLowerCase();
        var otpVal = $.trim($("#txtForgotOtp").val());

        $("#btnVerifyForgotOtp").prop("disabled", true);
        $("#lblBtnVerifyForgotOtp").text("Verifying...");

        ApiClient.post("/api/auth/verify-otp", {
            email: emailVal,
            purpose: "ForgotPassword",
            otpCode: otpVal
        }).done(function (response) {
            $("#btnVerifyForgotOtp").prop("disabled", false);
            $("#lblBtnVerifyForgotOtp").text("Verify code");

            if (response && response.success) {
                otpVerified = true;
                $("#lblForgotOtpVerifiedBadge").removeClass("d-none");
                $("#lblForgotSuccess").text(response.message || RideNowMessages.otpVerifiedSuccess).removeClass("d-none");
                RideNowCommon.showToast(response.message || RideNowMessages.otpVerifiedSuccess, "success");
                $("#txtForgotNewPassword").trigger("focus");
            } else {
                otpVerified = false;
                $("#lblForgotAlert").text((response && response.message) ? response.message : RideNowMessages.otpMismatchOrExpired).removeClass("d-none");
            }
        }).fail(function (jqxhr) {
            otpVerified = false;
            $("#btnVerifyForgotOtp").prop("disabled", false);
            $("#lblBtnVerifyForgotOtp").text("Verify code");
            $("#lblForgotAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function submitPasswordReset() {
        clearMessages();

        if (!$("#frmForgotPassword").valid()) {
            return;
        }

        var emailVal = $.trim($("#txtForgotEmail").val()).toLowerCase();
        var otpVal = $.trim($("#txtForgotOtp").val());
        var newPasswordVal = $("#txtForgotNewPassword").val();
        var confirmPasswordVal = $("#txtForgotConfirmPassword").val();

        $("#btnResetPassword").prop("disabled", true);
        $("#lblBtnResetPassword").text("Resetting password...");

        ApiClient.post("/api/auth/forgot-password", {
            email: emailVal,
            otpCode: otpVal,
            newPassword: newPasswordVal,
            confirmNewPassword: confirmPasswordVal
        }).done(function (response) {
            if (response && response.success) {
                var msg = response.message || RideNowMessages.passwordResetSuccess;
                $("#lblForgotSuccess").text(msg).removeClass("d-none");
                RideNowCommon.showToast(msg, "success");
                window.setTimeout(function () {
                    window.location.href = "/Account/Login";
                }, 900);
            } else {
                $("#lblForgotAlert").text((response && response.message) ? response.message : RideNowMessages.unexpectedServerCondition).removeClass("d-none");
                $("#btnResetPassword").prop("disabled", false);
                $("#lblBtnResetPassword").text("Reset password and sign in");
            }
        }).fail(function (jqxhr) {
            $("#lblForgotAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
            $("#btnResetPassword").prop("disabled", false);
            $("#lblBtnResetPassword").text("Reset password and sign in");
        });
    }

    function bindEvents() {
        $("#btnSendForgotOtp").on("click", function () {
            sendForgotOtp();
        });

        $("#btnVerifyForgotOtp").on("click", function () {
            verifyForgotOtp();
        });

        $("#btnResetPassword").on("click", function () {
            submitPasswordReset();
        });

        $("#txtForgotEmail").on("input", function () {
            if (otpVerified) {
                otpVerified = false;
                $("#lblForgotOtpVerifiedBadge").addClass("d-none");
            }
        });

        $("#btnToggleForgotPwd").on("click", function () {
            var newPwd = $("#txtForgotNewPassword");
            var confPwd = $("#txtForgotConfirmPassword");
            var isPassword = newPwd.attr("type") === "password";
            newPwd.attr("type", isPassword ? "text" : "password");
            confPwd.attr("type", isPassword ? "text" : "password");
            $(this).text(isPassword ? "Hide passwords" : "Show passwords");
        });
    }

    $(function () {
        initValidation();
        bindEvents();
    });

    return {
        sendForgotOtp: sendForgotOtp,
        verifyForgotOtp: verifyForgotOtp,
        submitPasswordReset: submitPasswordReset
    };
})();