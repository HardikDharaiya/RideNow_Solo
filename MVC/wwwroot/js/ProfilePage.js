var ProfilePage = (function () {
    var dobPicker = null;
    var expiryPicker = null;
    var loadedUserEmail = "";
    var pwdOtpCooldownTimer = null;
    var pwdOtpVerified = false;

    function initKendoPickers() {
        var today = new Date();
        var maxDob = new Date(today.getFullYear() - 21, today.getMonth(), today.getDate());

        if ($.fn.kendoDatePicker) {
            dobPicker = $("#txtDateOfBirth").kendoDatePicker({
                format: "yyyy-MM-dd",
                max: maxDob,
                change: function () {
                    refreshLiveTelemetryFromInputs();
                }
            }).data("kendoDatePicker");

            expiryPicker = $("#txtLicenseExpiry").kendoDatePicker({
                format: "yyyy-MM-dd",
                min: today,
                change: function () {
                    refreshLiveTelemetryFromInputs();
                }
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

        $("#frmProfile").validate({
            errorElement: "label",
            errorClass: "error",
            rules: {
                txtFullName: {
                    required: true,
                    minlength: 2,
                    maxlength: 100
                },
                txtMobile: {
                    required: true,
                    indianMobileRegex: true
                },
                txtDrivingLicense: {
                    indianLicenseRegex: true
                }
            },
            messages: {
                txtFullName: {
                    required: RideNowMessages.requiredFullName,
                    minlength: RideNowMessages.lengthFullName,
                    maxlength: RideNowMessages.lengthFullName
                },
                txtMobile: {
                    required: RideNowMessages.requiredMobileNumber,
                    indianMobileRegex: RideNowMessages.formatMobileNumber
                },
                txtDrivingLicense: {
                    indianLicenseRegex: RideNowMessages.formatDrivingLicense
                }
            }
        });

        $("#frmChangePassword").validate({
            errorElement: "label",
            errorClass: "error",
            rules: {
                txtPwdOtp: {
                    required: true,
                    sixDigitOtpRegex: true
                },
                txtCurrentPassword: {
                    required: true
                },
                txtNewPassword: {
                    required: true,
                    strongPasswordRegex: true
                },
                txtConfirmNewPassword: {
                    required: true,
                    equalTo: "#txtNewPassword"
                }
            },
            messages: {
                txtPwdOtp: {
                    required: RideNowMessages.otpFormatRequired,
                    sixDigitOtpRegex: RideNowMessages.otpFormatRequired
                },
                txtCurrentPassword: {
                    required: RideNowMessages.requiredPassword
                },
                txtNewPassword: {
                    required: RideNowMessages.requiredPassword,
                    strongPasswordRegex: RideNowMessages.formatPassword
                },
                txtConfirmNewPassword: {
                    required: RideNowMessages.requiredPassword,
                    equalTo: RideNowMessages.passwordConfirmMismatch
                }
            }
        });
    }

    function loadProfile() {
        if (!RideNowCommon.enforceClientRoleGuard(null)) {
            return;
        }

        ApiClient.get("/api/profile").done(function (response) {
            if (response && response.success && response.data) {
                populateProfileFields(response.data);
            }
        }).fail(function (jqxhr) {
            var msg = ApiClient.extractErrorMessage(jqxhr);
            $("#lblProfileAlert").text(msg).removeClass("d-none");
        });

        loadDriverTripMetrics();
    }

    function loadDriverTripMetrics() {
        ApiClient.get("/api/booking/my", { page: 1, pageSize: 100 }).done(function (res) {
            if (!res || !res.success || !res.data) {
                return;
            }

            var list = Array.isArray(res.data.data) ? res.data.data : [];
            var totalTrips = typeof res.data.total === "number" ? res.data.total : list.length;
            var activeCount = 0;
            var completedCount = 0;
            var settledSpend = 0;

            for (var i = 0; i < list.length; i++) {
                var b = list[i];
                var st = b.cStatus || "";
                if (st === "Confirmed" || st === "Active" || st === "Pending") {
                    activeCount++;
                }
                if (st === "Completed") {
                    completedCount++;
                }
                if (st === "Confirmed" || st === "Active" || st === "Completed") {
                    settledSpend += Number(b.cTotalAmount || 0);
                }
            }

            if (window.RideNowAnimations) {
                RideNowAnimations.animateCountUp("lblProfTotalTrips", totalTrips, {});
                RideNowAnimations.animateCountUp("lblProfActiveTrips", activeCount, {});
                RideNowAnimations.animateCountUp("lblProfCompletedTrips", completedCount, {});
            } else {
                $("#lblProfTotalTrips").text(String(totalTrips));
                $("#lblProfActiveTrips").text(String(activeCount));
                $("#lblProfCompletedTrips").text(String(completedCount));
            }

            $("#lblProfTotalSpend").text(RideNowCommon.formatInr(settledSpend));
        });
    }

    function populateProfileFields(user) {
        loadedUserEmail = (user.cEmail || "").toLowerCase();

        $("#lblCardFullName").text(user.cFullName || "Driver");
        $("#lblCardEmail").text(user.cEmail || "");
        $("#lblCardRole").text(user.cRole || "Customer");

        $("#txtFullName").val(user.cFullName || "");
        $("#txtEmailReadonly").val(user.cEmail || "");
        $("#txtMobile").val(user.cMobile || "");
        $("#txtDrivingLicense").val(user.cDrivingLicenseNumber || "");
        $("#txtAddress").val(user.cAddress || "");

        if (user.cDateOfBirth) {
            var dobDate = new Date(user.cDateOfBirth);
            if (dobPicker) {
                dobPicker.value(dobDate);
            } else {
                $("#txtDateOfBirth").val(String(user.cDateOfBirth).substring(0, 10));
            }
        }

        if (user.cLicenseExpiry) {
            var expDate = new Date(user.cLicenseExpiry);
            if (expiryPicker) {
                expiryPicker.value(expDate);
            } else {
                $("#txtLicenseExpiry").val(String(user.cLicenseExpiry).substring(0, 10));
            }
        }

        if (user.cProfileImage) {
            var fullAvatarUrl = user.cProfileImage.indexOf("http") === 0
                ? user.cProfileImage
                : ApiClient.buildUrl(user.cProfileImage);
            $("#imgProfilePreview").attr("src", fullAvatarUrl);
            try {
                sessionStorage.setItem("rn_user_avatar", user.cProfileImage);
            } catch (err) {
            }
        }

        try {
            if (user.cFullName) {
                sessionStorage.setItem("rn_user_name", user.cFullName);
            }
            if (user.cEmail) {
                sessionStorage.setItem("rn_user_email", user.cEmail);
            }
        } catch (err) {
        }

        updatePassTelemetry(user);
        RideNowCommon.hydrateNavbarIdentity();
    }

    function refreshLiveTelemetryFromInputs() {
        var dobVal = dobPicker && dobPicker.value() ? dobPicker.value().toISOString() : $("#txtDateOfBirth").val();
        var expVal = expiryPicker && expiryPicker.value() ? expiryPicker.value().toISOString() : $("#txtLicenseExpiry").val();

        updatePassTelemetry({
            cFullName: $.trim($("#txtFullName").val()),
            cEmail: $.trim($("#txtEmailReadonly").val()),
            cMobile: $.trim($("#txtMobile").val()),
            cDateOfBirth: dobVal,
            cDrivingLicenseNumber: $.trim($("#txtDrivingLicense").val()).toUpperCase(),
            cLicenseExpiry: expVal,
            cAddress: $.trim($("#txtAddress").val())
        });
    }

    function updatePassTelemetry(user) {
        var checks = [
            Boolean(user.cFullName && user.cFullName.length >= 2),
            Boolean(user.cEmail && user.cEmail.length >= 5),
            Boolean(user.cMobile && /^[6-9]\d{9}$/.test(user.cMobile)),
            Boolean(user.cDateOfBirth),
            Boolean(user.cDrivingLicenseNumber && user.cDrivingLicenseNumber.length >= 13),
            Boolean(user.cLicenseExpiry),
            Boolean(user.cAddress && user.cAddress.length >= 3)
        ];

        var passed = 0;
        for (var i = 0; i < checks.length; i++) {
            if (checks[i]) {
                passed++;
            }
        }

        var pct = Math.round((passed / checks.length) * 100);
        $("#lblCompletenessPct").text(pct + "%");
        $("#barProfileCompleteness").css("width", pct + "%");

        var licRaw = (user.cDrivingLicenseNumber || "").toUpperCase().replace(/[\s\-]/g, "");
        if (licRaw.length >= 4) {
            var stateCode = licRaw.substring(0, 2);
            var rtoNum = licRaw.substring(2, 4);
            var stateLabel = stateCode === "GJ" ? "Gujarat RTO" : "Indian RTO";
            $("#lblPassRtoCode").text(stateCode + "-" + rtoNum + " (" + stateLabel + ")");
        } else {
            $("#lblPassRtoCode").text("Not Entered");
        }

        var isAgeEligible = false;
        if (user.cDateOfBirth) {
            var dob = new Date(user.cDateOfBirth);
            if (!isNaN(dob.getTime())) {
                var now = new Date();
                var age = now.getFullYear() - dob.getFullYear();
                var mDiff = now.getMonth() - dob.getMonth();
                if (mDiff < 0 || (mDiff === 0 && now.getDate() < dob.getDate())) {
                    age--;
                }
                isAgeEligible = age >= 21;
                $("#lblPassDriverAge").text(age + " Yrs (" + (isAgeEligible ? "21+ Eligible" : "Under 21") + ")");
            }
        } else {
            $("#lblPassDriverAge").text("DOB Needed");
        }

        var isLicenseValid = false;
        if (user.cLicenseExpiry) {
            var exp = new Date(user.cLicenseExpiry);
            if (!isNaN(exp.getTime())) {
                isLicenseValid = exp.getTime() > Date.now();
                var formattedExp = exp.toLocaleDateString("en-IN", { month: "short", year: "numeric" });
                $("#lblPassLicenseValidity").text(isLicenseValid ? ("Valid to " + formattedExp) : "Expired");
            }
        } else {
            $("#lblPassLicenseValidity").text("Expiry Needed");
        }

        var badge = $("#lblEligibilityBadge").removeClass("rn-badge-success rn-badge-warning");
        if (isAgeEligible && isLicenseValid && licRaw.length >= 13) {
            badge.addClass("rn-badge-success").text("Ready to Drive");
        } else {
            badge.addClass("rn-badge-warning").text("Complete License Info");
        }
    }

    function formatIsoDate(dateval, fallbacktext) {
        if (dateval instanceof Date && !isNaN(dateval.getTime())) {
            return kendo.toString(dateval, "yyyy-MM-dd");
        }
        return fallbacktext ? $.trim(fallbacktext) : null;
    }

    function saveProfileChanges() {
        $("#lblProfileAlert").addClass("d-none").text("");

        if (!$("#frmProfile").valid()) {
            return;
        }

        var rawLicense = $.trim($("#txtDrivingLicense").val()).toUpperCase().replace(/[\s\-]/g, "");
        var dobStr = formatIsoDate(dobPicker ? dobPicker.value() : null, $("#txtDateOfBirth").val());
        var expStr = formatIsoDate(expiryPicker ? expiryPicker.value() : null, $("#txtLicenseExpiry").val());

        var payload = {
            fullName: $.trim($("#txtFullName").val()),
            mobile: $.trim($("#txtMobile").val()),
            dateOfBirth: dobStr || null,
            drivingLicenseNumber: rawLicense || null,
            licenseExpiry: expStr || null,
            address: $.trim($("#txtAddress").val()) || null
        };

        $("#btnSaveProfile").prop("disabled", true);
        $("#lblBtnSaveProfile").text("Saving...");

        ApiClient.put("/api/profile", payload).done(function (response) {
            $("#btnSaveProfile").prop("disabled", false);
            $("#lblBtnSaveProfile").text("Save profile changes");

            if (response && response.success && response.data) {
                populateProfileFields(response.data);
                RideNowCommon.showToast(response.message || RideNowMessages.profileUpdatedSuccess, "success");
            } else {
                var msg = (response && response.message) ? response.message : RideNowMessages.validationSummaryError;
                $("#lblProfileAlert").text(msg).removeClass("d-none");
            }
        }).fail(function (jqxhr) {
            $("#btnSaveProfile").prop("disabled", false);
            $("#lblBtnSaveProfile").text("Save profile changes");
            $("#lblProfileAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function uploadProfilePhoto() {
        $("#lblProfileAlert").addClass("d-none").text("");
        var fileInput = document.getElementById("txtPhotoFile");
        if (!fileInput || !fileInput.files || fileInput.files.length === 0) {
            $("#lblProfileAlert").text(RideNowMessages.fileUploadMissing).removeClass("d-none");
            return;
        }

        var selectedFile = fileInput.files[0];
        if (selectedFile.size > 5242880) {
            $("#lblProfileAlert").text(RideNowMessages.fileUploadSizeExceeded).removeClass("d-none");
            return;
        }

        var formData = new FormData();
        formData.append("photo", selectedFile);

        $("#btnUploadPhoto").prop("disabled", true);
        $("#lblBtnUploadPhoto").text("Uploading...");

        ApiClient.postFormData("/api/profile/photo", formData).done(function (response) {
            $("#btnUploadPhoto").prop("disabled", false);
            $("#lblBtnUploadPhoto").text("Upload photo");

            if (response && response.success && response.data && response.data.profileImage) {
                var newPath = response.data.profileImage;
                var fullUrl = newPath.indexOf("http") === 0 ? newPath : ApiClient.buildUrl(newPath);
                $("#imgProfilePreview").attr("src", fullUrl);
                $("#lblSelectedPhotoName").text("Uploaded: " + selectedFile.name);
                try {
                    sessionStorage.setItem("rn_user_avatar", newPath);
                } catch (err) {
                }
                RideNowCommon.hydrateNavbarIdentity();
                RideNowCommon.showToast(response.message || RideNowMessages.profilePhotoUpdatedSuccess, "success");
                fileInput.value = "";
            } else {
                var msg = (response && response.message) ? response.message : RideNowMessages.fileUploadMissing;
                $("#lblProfileAlert").text(msg).removeClass("d-none");
            }
        }).fail(function (jqxhr) {
            $("#btnUploadPhoto").prop("disabled", false);
            $("#lblBtnUploadPhoto").text("Upload photo");
            $("#lblProfileAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function clearPasswordAlerts() {
        $("#lblPasswordAlert").addClass("d-none").text("");
        $("#lblPasswordSuccess").addClass("d-none").text("");
    }

    function startPwdOtpCooldown(seconds) {
        if (pwdOtpCooldownTimer) {
            window.clearInterval(pwdOtpCooldownTimer);
        }

        var remaining = seconds;
        $("#btnSendPwdOtp").prop("disabled", true);
        $("#lblPwdOtpTimer").removeClass("d-none").text("You can request a new code in " + remaining + " seconds.");

        pwdOtpCooldownTimer = window.setInterval(function () {
            remaining--;
            if (remaining <= 0) {
                window.clearInterval(pwdOtpCooldownTimer);
                pwdOtpCooldownTimer = null;
                $("#btnSendPwdOtp").prop("disabled", false);
                $("#lblBtnSendPwdOtp").text("Resend OTP");
                $("#lblPwdOtpTimer").addClass("d-none").text("");
            } else {
                $("#lblPwdOtpTimer").text("You can request a new code in " + remaining + " seconds.");
            }
        }, 1000);
    }

    function sendPasswordOtp() {
        clearPasswordAlerts();
        pwdOtpVerified = false;
        $("#lblPwdOtpVerifiedBadge").addClass("d-none");

        $("#btnSendPwdOtp").prop("disabled", true);
        $("#lblBtnSendPwdOtp").text("Sending...");

        ApiClient.post("/api/profile/send-password-otp", {}).done(function (response) {
            if (response && response.success) {
                var msg = response.message || RideNowMessages.otpSentSuccess;
                $("#lblPasswordSuccess").text(msg).removeClass("d-none");
                RideNowCommon.showToast(msg, "success");
                $("#lblBtnSendPwdOtp").text("OTP Sent");
                startPwdOtpCooldown(45);
                $("#txtPwdOtp").trigger("focus");
            } else {
                $("#lblPasswordAlert").text((response && response.message) ? response.message : RideNowMessages.unexpectedServerCondition).removeClass("d-none");
                $("#btnSendPwdOtp").prop("disabled", false);
                $("#lblBtnSendPwdOtp").text("Send OTP");
            }
        }).fail(function (jqxhr) {
            $("#lblPasswordAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
            $("#btnSendPwdOtp").prop("disabled", false);
            $("#lblBtnSendPwdOtp").text("Send OTP");
        });
    }

    function verifyPasswordOtp() {
        clearPasswordAlerts();

        if (!$("#txtPwdOtp").valid()) {
            return;
        }

        var targetEmail = loadedUserEmail || $.trim($("#txtEmailReadonly").val()).toLowerCase();
        var otpVal = $.trim($("#txtPwdOtp").val());

        $("#btnVerifyPwdOtp").prop("disabled", true);
        $("#lblBtnVerifyPwdOtp").text("Verifying...");

        ApiClient.post("/api/auth/verify-otp", {
            email: targetEmail,
            purpose: "ChangePassword",
            otpCode: otpVal
        }).done(function (response) {
            $("#btnVerifyPwdOtp").prop("disabled", false);
            $("#lblBtnVerifyPwdOtp").text("Verify");

            if (response && response.success) {
                pwdOtpVerified = true;
                $("#lblPwdOtpVerifiedBadge").removeClass("d-none");
                $("#lblPasswordSuccess").text(response.message || RideNowMessages.otpVerifiedSuccess).removeClass("d-none");
                RideNowCommon.showToast(response.message || RideNowMessages.otpVerifiedSuccess, "success");
            } else {
                pwdOtpVerified = false;
                $("#lblPasswordAlert").text((response && response.message) ? response.message : RideNowMessages.otpMismatchOrExpired).removeClass("d-none");
            }
        }).fail(function (jqxhr) {
            pwdOtpVerified = false;
            $("#btnVerifyPwdOtp").prop("disabled", false);
            $("#lblBtnVerifyPwdOtp").text("Verify");
            $("#lblPasswordAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function submitPasswordChange() {
        clearPasswordAlerts();

        if (!$("#frmChangePassword").valid()) {
            return;
        }

        var payload = {
            currentPassword: $("#txtCurrentPassword").val(),
            newPassword: $("#txtNewPassword").val(),
            confirmNewPassword: $("#txtConfirmNewPassword").val(),
            otpCode: $.trim($("#txtPwdOtp").val())
        };

        $("#btnChangePassword").prop("disabled", true);
        $("#lblBtnChangePassword").text("Updating...");

        ApiClient.post("/api/profile/password", payload).done(function (response) {
            $("#btnChangePassword").prop("disabled", false);
            $("#lblBtnChangePassword").text("Update password");

            if (response && response.success) {
                pwdOtpVerified = false;
                $("#lblPwdOtpVerifiedBadge").addClass("d-none");
                $("#frmChangePassword")[0].reset();
                $("#lblPasswordSuccess").text(response.message || RideNowMessages.passwordUpdatedSuccess).removeClass("d-none");
                RideNowCommon.showToast(response.message || RideNowMessages.passwordUpdatedSuccess, "success");
            } else {
                var msg = (response && response.message) ? response.message : RideNowMessages.currentPasswordIncorrect;
                $("#lblPasswordAlert").text(msg).removeClass("d-none");
            }
        }).fail(function (jqxhr) {
            $("#btnChangePassword").prop("disabled", false);
            $("#lblBtnChangePassword").text("Update password");
            $("#lblPasswordAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function bindEvents() {
        $("#btnSaveProfile").on("click", function () {
            saveProfileChanges();
        });

        $("#txtPhotoFile").on("change", function () {
            var fileInput = this;
            if (fileInput.files && fileInput.files.length > 0) {
                var f = fileInput.files[0];
                $("#lblSelectedPhotoName").text(f.name);
                if (window.URL && window.URL.createObjectURL) {
                    var previewUrl = window.URL.createObjectURL(f);
                    $("#imgProfilePreview").attr("src", previewUrl);
                }
            } else {
                $("#lblSelectedPhotoName").text("No file selected");
            }
        });

        $("#btnUploadPhoto").on("click", function () {
            uploadProfilePhoto();
        });

        $("#frmProfile").on("input", "input", function () {
            refreshLiveTelemetryFromInputs();
        });

        $("#btnToggleProfilePasswords").on("click", function () {
            var inputs = $(".rn-prof-pwd-input");
            var isPassword = inputs.first().attr("type") === "password";
            inputs.attr("type", isPassword ? "text" : "password");
            $(this).text(isPassword ? "Hide passwords" : "Show passwords");
        });

        $("#btnSendPwdOtp").on("click", function () {
            sendPasswordOtp();
        });

        $("#btnVerifyPwdOtp").on("click", function () {
            verifyPasswordOtp();
        });

        $("#btnChangePassword").on("click", function () {
            submitPasswordChange();
        });
    }

    $(function () {
        initKendoPickers();
        initValidation();
        bindEvents();
        loadProfile();
    });

    return {
        loadProfile: loadProfile,
        sendPasswordOtp: sendPasswordOtp,
        verifyPasswordOtp: verifyPasswordOtp
    };
})();