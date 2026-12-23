(function ($, kendo) {
    if ($ && kendo && kendo.ui && kendo.ui.Widget) {
        var CityLocationPicker = kendo.ui.Widget.extend({
            init: function (element, options) {
                var that = this;
                kendo.ui.Widget.fn.init.call(that, element, options);
                that._allLocations = [];
                that._buildDom();
                that._loadLocations();
            },
            options: {
                name: "CityLocationPicker",
                cityPlaceholder: "All Gujarat cities",
                locationPlaceholder: "Select pickup hub",
                selectedCity: "",
                selectedLocationId: null,
                change: null
            },
            events: ["change"],
            _buildDom: function () {
                var that = this;
                var wrapper = $(that.element).addClass("rn-city-location-widget row g-2");
                wrapper.empty();

                var baseId = wrapper.attr("id") || "clpWidget";
                var cityCol = $('<div class="col-12 col-sm-6"></div>');
                var locCol = $('<div class="col-12 col-sm-6"></div>');

                that._cmbCityInput = $('<input id="cmbCity_' + baseId + '" class="w-100" />').appendTo(cityCol);
                that._cmbLocationInput = $('<input id="cmbLocation_' + baseId + '" class="w-100" />').appendTo(locCol);

                wrapper.append(cityCol).append(locCol);

                that._cityDropDown = that._cmbCityInput.kendoDropDownList({
                    optionLabel: that.options.cityPlaceholder,
                    dataTextField: "text",
                    dataValueField: "value",
                    dataSource: [],
                    change: function () {
                        var chosenCity = that._cityDropDown.value();
                        that._filterLocationsByCity(chosenCity, null);
                        that.trigger("change", {
                            city: chosenCity,
                            locationId: that.getLocationId()
                        });
                    }
                }).data("kendoDropDownList");

                that._locationDropDown = that._cmbLocationInput.kendoDropDownList({
                    optionLabel: that.options.locationPlaceholder,
                    dataTextField: "cLocationName",
                    dataValueField: "cLocationId",
                    dataSource: [],
                    change: function () {
                        that.trigger("change", {
                            city: that.getCity(),
                            locationId: that.getLocationId()
                        });
                    }
                }).data("kendoDropDownList");
            },
            _loadLocations: function () {
                var that = this;
                ApiClient.get("/api/location").done(function (res) {
                    if (res && res.success && Array.isArray(res.data)) {
                        that._allLocations = res.data;
                        that._populateCities();
                    }
                }).fail(function () {
                    ApiClient.get("/api/lookup/cities").done(function (cityres) {
                        if (cityres && cityres.success && Array.isArray(cityres.data)) {
                            var cityItems = [];
                            for (var i = 0; i < cityres.data.length; i++) {
                                cityItems.push({ text: cityres.data[i], value: cityres.data[i] });
                            }
                            that._cityDropDown.dataSource.data(cityItems);
                        }
                    });
                });
            },
            _populateCities: function () {
                var that = this;
                var seen = {};
                var cities = [];

                for (var i = 0; i < that._allLocations.length; i++) {
                    var cityVal = that._allLocations[i].cCity;
                    if (cityVal && !seen[cityVal]) {
                        seen[cityVal] = true;
                        cities.push({ text: cityVal, value: cityVal });
                    }
                }

                that._cityDropDown.dataSource.data(cities);
                if (that.options.selectedCity) {
                    that._cityDropDown.value(that.options.selectedCity);
                }
                that._filterLocationsByCity(that._cityDropDown.value(), that.options.selectedLocationId);
            },
            _filterLocationsByCity: function (cityname, presetlocationid) {
                var that = this;
                var filtered = [];

                for (var i = 0; i < that._allLocations.length; i++) {
                    var loc = that._allLocations[i];
                    if (!cityname || loc.cCity === cityname) {
                        filtered.push(loc);
                    }
                }

                that._locationDropDown.dataSource.data(filtered);
                if (presetlocationid) {
                    that._locationDropDown.value(String(presetlocationid));
                } else {
                    that._locationDropDown.value("");
                }
            },
            getCity: function () {
                return this._cityDropDown ? this._cityDropDown.value() : "";
            },
            getLocationId: function () {
                if (!this._locationDropDown) {
                    return null;
                }
                var rawVal = this._locationDropDown.value();
                var parsed = parseInt(rawVal, 10);
                return isNaN(parsed) ? null : parsed;
            },
            setValues: function (cityname, locationid) {
                if (!this._cityDropDown) {
                    return;
                }
                this._cityDropDown.value(cityname || "");
                this._filterLocationsByCity(cityname || "", locationid);
            }
        });

        kendo.ui.plugin(CityLocationPicker);
    }
})(window.jQuery, window.kendo);

var RideNowCommon = (function () {
    var notificationPollTimer = null;
    var kendoToastInstance = null;

    function initTheme() {
        var savedTheme = "light";
        try {
            savedTheme = localStorage.getItem("rn_theme") || "light";
        } catch (err) {
            savedTheme = "light";
        }
        applyTheme(savedTheme);

        $(document).on("click", "#btnThemeToggle", function () {
            var current = document.documentElement.getAttribute("data-theme") === "dark" ? "dark" : "light";
            var nextTheme = current === "dark" ? "light" : "dark";
            applyTheme(nextTheme);
        });
    }

    function applyTheme(themename) {
        if (themename === "dark") {
            document.documentElement.setAttribute("data-theme", "dark");
            $("#icoThemeToggle").removeClass("bi-moon-stars").addClass("bi-sun");
        } else {
            document.documentElement.removeAttribute("data-theme");
            $("#icoThemeToggle").removeClass("bi-sun").addClass("bi-moon-stars");
        }
        try {
            localStorage.setItem("rn_theme", themename);
        } catch (err) {
        }
        $(document).trigger("ridenow:themechanged", [themename]);
    }

    function openLeftDrawer(drawerselector, backdropselector, togglebtnselector) {
        var drawer = $(drawerselector);
        var backdrop = $(backdropselector);
        if (drawer.length === 0) {
            return;
        }
        drawer.removeAttr("inert").removeAttr("aria-hidden").addClass("is-open");
        backdrop.addClass("is-open");
        $(togglebtnselector).attr("aria-expanded", "true");
        $("body").addClass("rn-drawer-open");
    }

    function closeAllDrawers() {
        var drawers = $("#pnlMobileDrawer, #pnlAdminSidebar");
        var wasOpen = drawers.filter(".is-open").length > 0;
        var activeEl = document.activeElement;

        if (activeEl && activeEl !== document.body) {
            var insideDrawer = $(activeEl).closest("#pnlMobileDrawer, #pnlAdminSidebar").length > 0;
            if (insideDrawer) {
                activeEl.blur();
                var visibleToggle = $("#btnMobileMenuToggle:visible, #btnAdminSidebarToggle:visible").first();
                if (visibleToggle.length > 0) {
                    visibleToggle.trigger("focus");
                }
            }
        }

        drawers.removeClass("is-open");
        $("#pnlMobileDrawer").attr("inert", "inert").removeAttr("aria-hidden");
        $("#pnlMobileBackdrop, #pnlAdminBackdrop").removeClass("is-open");
        $("#btnMobileMenuToggle, #btnAdminSidebarToggle").attr("aria-expanded", "false");
        $("body").removeClass("rn-drawer-open");
        if (wasOpen) {
            window.setTimeout(function () {
                window.dispatchEvent(new Event("resize"));
            }, 160);
        }
    }

    function bindNavigationControls() {
        $(document).on("click", "#btnMobileMenuToggle", function () {
            if ($("#pnlMobileDrawer").hasClass("is-open")) {
                closeAllDrawers();
            } else {
                openLeftDrawer("#pnlMobileDrawer", "#pnlMobileBackdrop", "#btnMobileMenuToggle");
            }
        });

        $(document).on("click", "#btnCloseMobileDrawer, #pnlMobileBackdrop", function () {
            closeAllDrawers();
        });

        $(document).on("click", "#pnlMobileDrawer a.rn-nav-link", function () {
            closeAllDrawers();
        });

        $(document).on("click", "#btnAdminSidebarToggle", function () {
            if ($("#pnlAdminSidebar").hasClass("is-open")) {
                closeAllDrawers();
            } else {
                openLeftDrawer("#pnlAdminSidebar", "#pnlAdminBackdrop", "#btnAdminSidebarToggle");
            }
        });

        $(document).on("click", "#btnCloseAdminSidebar, #pnlAdminBackdrop", function () {
            closeAllDrawers();
        });

        $(document).on("keydown", function (e) {
            if (e.key === "Escape") {
                closeAllDrawers();
            }
        });

        $(window).on("resize", function () {
            if (window.innerWidth >= 992) {
                closeAllDrawers();
            }
        });
    }

    function highlightActiveNavigation() {
        var currentPath = (window.location.pathname || "/").toLowerCase();
        $(".rn-navbar a.rn-nav-link, #pnlAdminSidebar a.rn-nav-link, #pnlMobileDrawer a.rn-nav-link").each(function () {
            var href = ($(this).attr("href") || "").toLowerCase();
            if (!href) {
                return;
            }
            var isHome = (currentPath === "/" || currentPath === "/home" || currentPath === "/home/index") && href === "/home/index";
            var isExact = currentPath === href || (href.length > 1 && currentPath.indexOf(href.split("/index")[0] + "/") === 0);
            if (isHome || isExact) {
                $(this).addClass("active").attr("aria-current", "page");
            }
        });
    }

    function initViewModeToggle(storagekey, containerselector, gridbtnselector, listbtnselector, defaultmode) {
        var savedMode = defaultmode || "grid";
        try {
            var stored = localStorage.getItem(storagekey);
            if (stored === "grid" || stored === "list") {
                savedMode = stored;
            }
        } catch (err) {
        }

        function applyMode(mode) {
            var container = $(containerselector);
            container.removeClass("rn-mode-grid rn-mode-list").addClass(mode === "list" ? "rn-mode-list" : "rn-mode-grid");
            $(gridbtnselector).toggleClass("active", mode === "grid").attr("aria-pressed", mode === "grid" ? "true" : "false");
            $(listbtnselector).toggleClass("active", mode === "list").attr("aria-pressed", mode === "list" ? "true" : "false");
            try {
                localStorage.setItem(storagekey, mode);
            } catch (err) {
            }
        }

        applyMode(savedMode);

        $(document).off("click.rnview_" + storagekey, gridbtnselector).on("click.rnview_" + storagekey, gridbtnselector, function () {
            applyMode("grid");
        });

        $(document).off("click.rnview_" + storagekey, listbtnselector).on("click.rnview_" + storagekey, listbtnselector, function () {
            applyMode("list");
        });
    }

    function initCollapsibleFilter(togglebtnselector, panelselector, defaultcollapsedmobile) {
        var panel = $(panelselector);
        var btn = $(togglebtnselector);
        if (panel.length === 0 || btn.length === 0) {
            return;
        }

        if (defaultcollapsedmobile && window.innerWidth < 1024) {
            panel.addClass("is-mobile-collapsed");
            btn.attr("aria-expanded", "false");
        }

        btn.off("click.rnfilter").on("click.rnfilter", function () {
            var nowCollapsed = panel.toggleClass("is-mobile-collapsed").hasClass("is-mobile-collapsed");
            btn.attr("aria-expanded", nowCollapsed ? "false" : "true");
        });
    }

    function hydrateNavbarIdentity() {
        var token = null;
        var fullName = null;
        var role = null;
        var avatar = null;

        try {
            token = sessionStorage.getItem("rn_access_token");
            fullName = sessionStorage.getItem("rn_user_name");
            role = sessionStorage.getItem("rn_user_role");
            avatar = sessionStorage.getItem("rn_user_avatar");
        } catch (err) {
        }

        if (token && fullName) {
            $("#lstGuestActions, #lstDrawerGuestActions").addClass("d-none");
            $("#lstUserActions, #lstDrawerUserActions").removeClass("d-none");
            $("#lblNavbarUserName, #lblDrawerUserName").text(fullName);
            $("#lblNavbarUserRole").text(role || "Customer");

            if (avatar) {
                var fullImgUrl = avatar.indexOf("http") === 0 ? avatar : ApiClient.buildUrl(avatar);
                $("#imgNavbarAvatar").attr("src", fullImgUrl).removeClass("d-none");
                $("#icoNavbarAvatarFallback").addClass("d-none");
            } else {
                $("#imgNavbarAvatar").addClass("d-none");
                $("#icoNavbarAvatarFallback").removeClass("d-none");
            }

            if (role === "Admin") {
                $("#lnkAdminDashboardNav, #lnkMobileAdminNav").removeClass("d-none");
            } else {
                $("#lnkAdminDashboardNav, #lnkMobileAdminNav").addClass("d-none");
            }

            startNotificationPolling();
        } else {
            $("#lstGuestActions, #lstDrawerGuestActions").removeClass("d-none");
            $("#lstUserActions, #lstDrawerUserActions").addClass("d-none");
            $("#lnkAdminDashboardNav, #lnkMobileAdminNav").addClass("d-none");
            stopNotificationPolling();
        }
    }

    function bindLogoutHandler() {
        $(document).on("click", ".btn-rn-logout-trigger", function (e) {
            e.preventDefault();
            closeAllDrawers();
            var refreshToken = null;
            try {
                refreshToken = sessionStorage.getItem("rn_refresh_token");
            } catch (err) {
            }

            ApiClient.post("/api/auth/logout", { refreshToken: refreshToken || "" }).always(function () {
                ApiClient.clearAuthSession();
                stopNotificationPolling();
                window.location.href = "/Account/Login";
            });
        });
    }

    function enforceClientRoleGuard(requiredrole) {
        var token = null;
        var role = null;
        try {
            token = sessionStorage.getItem("rn_access_token");
            role = sessionStorage.getItem("rn_user_role");
        } catch (err) {
        }

        if (!token) {
            window.location.href = "/Account/Login";
            return false;
        }

        if (requiredrole && role !== requiredrole) {
            window.location.href = "/Catalog/Index";
            return false;
        }

        return true;
    }

    function pollUnreadNotifications() {
        var token = null;
        try {
            token = sessionStorage.getItem("rn_access_token");
        } catch (err) {
        }
        if (!token) {
            return;
        }

        ApiClient.get("/api/notification/unread-count").done(function (res) {
            if (res && res.success && typeof res.data === "number") {
                var count = res.data;
                var badge = $("#lblUnreadCount");
                if (count > 0) {
                    badge.text(count > 99 ? "99+" : String(count)).removeClass("d-none");
                } else {
                    badge.text("0").addClass("d-none");
                }
            }
        });
    }

    function startNotificationPolling() {
        stopNotificationPolling();
        pollUnreadNotifications();
        notificationPollTimer = window.setInterval(pollUnreadNotifications, 15000);
    }

    function stopNotificationPolling() {
        if (notificationPollTimer) {
            window.clearInterval(notificationPollTimer);
            notificationPollTimer = null;
        }
    }

    function showToast(message, type) {
        var toastType = type || "success";
        if (window.kendo && $("#kendoToastHost").length > 0) {
            if (!kendoToastInstance) {
                kendoToastInstance = $("#kendoToastHost").kendoNotification({
                    position: {
                        pinned: true,
                        top: 76,
                        right: 24
                    },
                    autoHideAfter: 4000,
                    stacking: "down"
                }).data("kendoNotification");
            }
            kendoToastInstance.show(message, toastType);
            return;
        }

        if (window.Swal) {
            Swal.fire({
                toast: true,
                position: "top-end",
                icon: toastType === "error" ? "error" : (toastType === "warning" ? "warning" : "success"),
                title: message,
                showConfirmButton: false,
                timer: 3800
            });
        }
    }

    function formatInr(amount) {
        var num = Number(amount);
        if (isNaN(num)) {
            num = 0;
        }
        return new Intl.NumberFormat("en-IN", {
            style: "currency",
            currency: "INR",
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        }).format(num);
    }

    function formatDateTimeDisplay(isostring) {
        if (!isostring) {
            return "-";
        }
        var d = new Date(isostring);
        if (isNaN(d.getTime())) {
            return "-";
        }
        return d.toLocaleString("en-IN", {
            day: "2-digit",
            month: "short",
            year: "numeric",
            hour: "2-digit",
            minute: "2-digit"
        });
    }

    function getCssVar(varname) {
        return getComputedStyle(document.documentElement).getPropertyValue(varname).trim();
    }

    $(function () {
        initTheme();
        bindNavigationControls();
        highlightActiveNavigation();
        hydrateNavbarIdentity();
        bindLogoutHandler();
    });

    return {
        initTheme: initTheme,
        applyTheme: applyTheme,
        closeAllDrawers: closeAllDrawers,
        initViewModeToggle: initViewModeToggle,
        initCollapsibleFilter: initCollapsibleFilter,
        hydrateNavbarIdentity: hydrateNavbarIdentity,
        enforceClientRoleGuard: enforceClientRoleGuard,
        pollUnreadNotifications: pollUnreadNotifications,
        showToast: showToast,
        formatInr: formatInr,
        formatDateTimeDisplay: formatDateTimeDisplay,
        getCssVar: getCssVar
    };
})();