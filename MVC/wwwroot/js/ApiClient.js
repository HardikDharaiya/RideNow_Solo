var ApiClient = (function () {
    var isRefreshingToken = false;
    var pendingQueue = [];

    function getBaseUrl() {
        if (window.RideNowConfig && window.RideNowConfig.apiBaseUrl) {
            return window.RideNowConfig.apiBaseUrl.replace(/\/+$/, "");
        }
        return "https://localhost:7101";
    }

    function buildUrl(endpoint) {
        if (!endpoint) {
            return getBaseUrl();
        }
        if (endpoint.indexOf("http://") === 0 || endpoint.indexOf("https://") === 0) {
            return endpoint;
        }
        var cleanPath = endpoint.charAt(0) === "/" ? endpoint : "/" + endpoint;
        return getBaseUrl() + cleanPath;
    }

    function saveAuthSession(authdata) {
        if (!authdata) {
            return;
        }
        try {
            if (authdata.accessToken) {
                sessionStorage.setItem("rn_access_token", authdata.accessToken);
            }
            if (authdata.refreshToken) {
                sessionStorage.setItem("rn_refresh_token", authdata.refreshToken);
            }
            if (authdata.userId) {
                sessionStorage.setItem("rn_user_id", String(authdata.userId));
            }
            if (authdata.fullName) {
                sessionStorage.setItem("rn_user_name", authdata.fullName);
            }
            if (authdata.email) {
                sessionStorage.setItem("rn_user_email", authdata.email);
            }
            if (authdata.role) {
                sessionStorage.setItem("rn_user_role", authdata.role);
            }
            if (authdata.profileImage !== undefined && authdata.profileImage !== null) {
                sessionStorage.setItem("rn_user_avatar", authdata.profileImage);
            }
        } catch (err) {
        }
    }

    function clearAuthSession() {
        try {
            sessionStorage.removeItem("rn_access_token");
            sessionStorage.removeItem("rn_refresh_token");
            sessionStorage.removeItem("rn_user_id");
            sessionStorage.removeItem("rn_user_name");
            sessionStorage.removeItem("rn_user_email");
            sessionStorage.removeItem("rn_user_role");
            sessionStorage.removeItem("rn_user_avatar");
        } catch (err) {
        }
    }

    function drainPendingQueue(succeeded) {
        var queueCopy = pendingQueue.slice(0);
        pendingQueue = [];
        for (var i = 0; i < queueCopy.length; i++) {
            queueCopy[i](succeeded);
        }
    }

    function attemptTokenRefresh(callback) {
        var storedRefresh = null;
        try {
            storedRefresh = sessionStorage.getItem("rn_refresh_token");
        } catch (err) {
            storedRefresh = null;
        }

        if (!storedRefresh) {
            callback(false);
            return;
        }

        pendingQueue.push(callback);
        if (isRefreshingToken) {
            return;
        }

        isRefreshingToken = true;

        $.ajax({
            url: buildUrl("/api/auth/refresh"),
            type: "POST",
            contentType: "application/json; charset=utf-8",
            dataType: "json",
            data: JSON.stringify({ refreshToken: storedRefresh })
        }).done(function (res) {
            isRefreshingToken = false;
            if (res && res.success && res.data && res.data.accessToken) {
                saveAuthSession(res.data);
                drainPendingQueue(true);
            } else {
                clearAuthSession();
                drainPendingQueue(false);
            }
        }).fail(function () {
            isRefreshingToken = false;
            clearAuthSession();
            drainPendingQueue(false);
        });
    }

    function isAnonymousAuthPath(urlpath) {
        if (!urlpath) {
            return false;
        }
        var lower = urlpath.toLowerCase();
        return lower.indexOf("/api/auth/login") !== -1
            || lower.indexOf("/api/auth/refresh") !== -1
            || lower.indexOf("/api/auth/register") !== -1
            || lower.indexOf("/api/auth/send-otp") !== -1
            || lower.indexOf("/api/auth/verify-otp") !== -1
            || lower.indexOf("/api/auth/forgot-password") !== -1;
    }

    function executeRequest(options, isretry) {
        var deferred = $.Deferred();
        var currentToken = null;

        try {
            currentToken = sessionStorage.getItem("rn_access_token");
        } catch (err) {
            currentToken = null;
        }

        var headers = $.extend({}, options.headers || {});
        if (currentToken) {
            headers["Authorization"] = "Bearer " + currentToken;
        }

        var ajaxConfig = {
            url: buildUrl(options.url),
            type: options.method || "GET",
            headers: headers,
            dataType: options.dataType || "json"
        };

        if (options.isFormData) {
            ajaxConfig.data = options.data;
            ajaxConfig.processData = false;
            ajaxConfig.contentType = false;
        } else if (options.data !== undefined && options.data !== null) {
            if (ajaxConfig.type === "GET") {
                ajaxConfig.data = options.data;
            } else {
                ajaxConfig.contentType = "application/json; charset=utf-8";
                ajaxConfig.data = typeof options.data === "string" ? options.data : JSON.stringify(options.data);
            }
        }

        $.ajax(ajaxConfig).done(function (response) {
            deferred.resolve(response);
        }).fail(function (jqxhr) {
            var isAuthEndpoint = isAnonymousAuthPath(options.url);

            if (jqxhr.status === 401 && !isretry && !isAuthEndpoint) {
                attemptTokenRefresh(function (refreshed) {
                    if (refreshed) {
                        executeRequest(options, true).done(function (retryres) {
                            deferred.resolve(retryres);
                        }).fail(function (retryxhr) {
                            deferred.reject(retryxhr);
                        });
                    } else {
                        clearAuthSession();
                        if (window.location.pathname.toLowerCase().indexOf("/account/login") === -1) {
                            window.location.href = "/Account/Login";
                        }
                        deferred.reject(jqxhr);
                    }
                });
                return;
            }

            deferred.reject(jqxhr);
        });

        return deferred.promise();
    }

    function get(url, queryparams) {
        return executeRequest({ url: url, method: "GET", data: queryparams }, false);
    }

    function post(url, payload) {
        return executeRequest({ url: url, method: "POST", data: payload }, false);
    }

    function put(url, payload) {
        return executeRequest({ url: url, method: "PUT", data: payload }, false);
    }

    function del(url) {
        return executeRequest({ url: url, method: "DELETE" }, false);
    }

    function postFormData(url, formdata) {
        return executeRequest({ url: url, method: "POST", data: formdata, isFormData: true }, false);
    }

    function extractErrorMessage(jqxhr) {
        if (jqxhr && jqxhr.responseJSON && jqxhr.responseJSON.message) {
            return jqxhr.responseJSON.message;
        }
        if (jqxhr && jqxhr.status === 401) {
            return RideNowMessages.unauthorizedAccess;
        }
        if (jqxhr && jqxhr.status === 403) {
            return RideNowMessages.forbiddenAccess;
        }
        if (jqxhr && jqxhr.status === 429) {
            return RideNowMessages.rateLimitExceeded;
        }
        return RideNowMessages.unexpectedServerCondition;
    }

    return {
        getBaseUrl: getBaseUrl,
        buildUrl: buildUrl,
        saveAuthSession: saveAuthSession,
        clearAuthSession: clearAuthSession,
        get: get,
        post: post,
        put: put,
        del: del,
        postFormData: postFormData,
        extractErrorMessage: extractErrorMessage
    };
})();