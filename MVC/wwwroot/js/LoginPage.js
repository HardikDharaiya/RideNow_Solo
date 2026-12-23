var LoginPage = (function () {
    function initValidation() {
        $("#frmLogin").validate({
            errorElement: "label",
            errorClass: "error",
            rules: {
                txtEmail: {
                    required: true,
                    email: true,
                    minlength: 5,
                    maxlength: 150
                },
                txtPassword: {
                    required: true
                }
            },
            messages: {
                txtEmail: {
                    required: RideNowMessages.requiredEmailAddress,
                    email: RideNowMessages.formatEmailAddress,
                    minlength: RideNowMessages.lengthEmailAddress,
                    maxlength: RideNowMessages.lengthEmailAddress
                },
                txtPassword: {
                    required: RideNowMessages.requiredPassword
                }
            }
        });
    }

    function restoreRememberedEmail() {
        try {
            var savedEmail = localStorage.getItem("rn_remembered_email");
            if (savedEmail) {
                $("#txtEmail").val(savedEmail);
                $("#chkRememberEmail").prop("checked", true);
            }
        } catch (err) {
        }
    }

    function bindEvents() {
        $("#btnTogglePassword").on("click", function () {
            var pwdInput = $("#txtPassword");
            var isPassword = pwdInput.attr("type") === "password";
            pwdInput.attr("type", isPassword ? "text" : "password");
            $(this).text(isPassword ? "Hide password" : "Show password");
        });

        $("#btnLogin").on("click", function () {
            submitLogin();
        });

        $("#frmLogin").on("keypress", "input", function (event) {
            if (event.which === 13) {
                event.preventDefault();
                submitLogin();
            }
        });
    }

    function submitLogin() {
        $("#lblLoginAlert").addClass("d-none").text("");

        if (!$("#frmLogin").valid()) {
            return;
        }

        var emailVal = $.trim($("#txtEmail").val());
        var passwordVal = $("#txtPassword").val();
        var rememberChecked = $("#chkRememberEmail").is(":checked");

        try {
            if (rememberChecked) {
                localStorage.setItem("rn_remembered_email", emailVal);
            } else {
                localStorage.removeItem("rn_remembered_email");
            }
        } catch (err) {
        }

        $("#btnLogin").prop("disabled", true);
        $("#lblBtnLoginText").text("Signing in...");

        ApiClient.post("/api/auth/login", {
            email: emailVal,
            password: passwordVal
        }).done(function (response) {
            if (response && response.success && response.data) {
                ApiClient.saveAuthSession(response.data);
                RideNowCommon.hydrateNavbarIdentity();
                RideNowCommon.showToast(response.message || RideNowMessages.loginSuccess, "success");

                var targetUrl = response.data.role === "Admin" ? "/Dashboard/Index" : "/Catalog/Index";
                window.setTimeout(function () {
                    window.location.href = targetUrl;
                }, 350);
            } else {
                var msg = (response && response.message) ? response.message : RideNowMessages.loginCredentialsMismatch;
                $("#lblLoginAlert").text(msg).removeClass("d-none");
                $("#btnLogin").prop("disabled", false);
                $("#lblBtnLoginText").text("Sign in");
            }
        }).fail(function (jqxhr) {
            var errorMsg = ApiClient.extractErrorMessage(jqxhr);
            $("#lblLoginAlert").text(errorMsg).removeClass("d-none");
            $("#btnLogin").prop("disabled", false);
            $("#lblBtnLoginText").text("Sign in");
        });
    }

    $(function () {
        initValidation();
        restoreRememberedEmail();
        bindEvents();
    });

    return {
        submitLogin: submitLogin
    };
})();