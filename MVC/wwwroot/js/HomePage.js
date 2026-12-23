var HomePage = (function () {
    var hubPicker = null;
    var pickupPicker = null;
    var returnPicker = null;

    function initPage() {
        var now = new Date();
        var defaultPickup = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1, 10, 0, 0);
        var defaultReturn = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 3, 10, 0, 0);

        if ($.fn.kendoCityLocationPicker) {
            hubPicker = $("#clpHomeHub").kendoCityLocationPicker({
                cityPlaceholder: "All Gujarat cities",
                locationPlaceholder: "Select pickup hub"
            }).data("kendoCityLocationPicker");
        }

        if ($.fn.kendoDateTimePicker) {
            pickupPicker = $("#txtHomePickup").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                min: now,
                value: defaultPickup
            }).data("kendoDateTimePicker");

            returnPicker = $("#txtHomeReturn").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                min: defaultPickup,
                value: defaultReturn
            }).data("kendoDateTimePicker");
        }

        if (window.RideNowAnimations) {
            RideNowAnimations.animateCountUp("lblHeroVehicles", 40, {});
            RideNowAnimations.animateCountUp("lblHeroHubs", 10, {});
            RideNowAnimations.animateCountUp("lblHeroTrips", 5050, { suffix: "+" });
            RideNowAnimations.animateCountUp("lblHeroRating", 4.9, { decimals: 1 });
        }

        RideNowCommon.initViewModeToggle(
            "rn_home_popular_view",
            "#lstHomePopularVehicles",
            "#btnHomeViewGrid",
            "#btnHomeViewList",
            "grid"
        );

        loadCategoriesAndRates();
        loadPopularVehicles();
        loadTestimonials();
    }

    function loadCategoriesAndRates() {
        $.when(
            ApiClient.get("/api/category"),
            ApiClient.get("/api/pricing/ratecards")
        ).done(function (catArgs, rateArgs) {
            var catRes = Array.isArray(catArgs) ? catArgs[0] : catArgs;
            var rateRes = Array.isArray(rateArgs) ? rateArgs[0] : rateArgs;
            var categories = (catRes && catRes.success && Array.isArray(catRes.data)) ? catRes.data : [];
            var rates = (rateRes && rateRes.success && Array.isArray(rateRes.data)) ? rateRes.data : [];
            renderCategoryCards(categories, rates);
        }).fail(function () {
            ApiClient.get("/api/category").done(function (res) {
                var categories = (res && res.success && Array.isArray(res.data)) ? res.data : [];
                renderCategoryCards(categories, []);
            });
        });
    }

    function renderCategoryCards(categories, ratecards) {
        var host = $("#lstHomeCategories").empty();
        var rateByCat = {};
        for (var r = 0; r < ratecards.length; r++) {
            rateByCat[ratecards[r].cCategoryId] = ratecards[r];
        }

        for (var i = 0; i < categories.length; i++) {
            var c = categories[i];
            var rc = rateByCat[c.cCategoryId];
            var col = $('<div class="col-12 col-sm-6 col-lg-4"></div>');
            var card = $('<article class="rn-ticket-card hover-lift p-3 p-md-4 h-100 justify-content-between"></article>');

            var top = $("<div></div>");
            var headRow = $('<div class="d-flex justify-content-between align-items-center gap-2 mb-2"></div>');
            headRow.append($('<span class="rn-badge rn-badge-secondary"></span>').text(c.cCategoryName));
            headRow.append($('<span class="rn-spec-chip"></span>').text((c.cDepositPercent || 15) + "% Deposit"));
            top.append(headRow);
            top.append($('<h3 class="h5 mb-2"></h3>').text(c.cCategoryName + " Fleet"));
            top.append($('<p class="small text-muted-ink mb-2"></p>').text(c.cDescription || ""));

            var bottom = $("<div></div>");
            bottom.append('<div class="rn-ticket-perforation my-2"></div>');
            var rateRow = $('<div class="d-flex justify-content-between align-items-center gap-2 mb-3"></div>');
            rateRow.append($('<span class="small text-muted-ink"></span>').text("Starting daily rate"));
            rateRow.append($('<strong class="h5 mb-0"></strong>').text(rc ? RideNowCommon.formatInr(rc.cDailyRate) : "INR 1,350.00"));

            var link = $('<a class="btn-rn-outline w-100"></a>')
                .attr("href", "/Catalog/Index?categoryId=" + encodeURIComponent(String(c.cCategoryId)))
                .text("Browse " + c.cCategoryName + " cars");

            bottom.append(rateRow).append(link);
            card.append(top).append(bottom);
            col.append(card);
            host.append(col);
        }
    }

    function loadPopularVehicles() {
        ApiClient.get("/api/lookup/popular-vehicles", { count: 4 }).done(function (res) {
            if (res && res.success && Array.isArray(res.data)) {
                renderPopularVehicles(res.data);
            }
        });
    }

    function renderPopularVehicles(vehicles) {
        var host = $("#lstHomePopularVehicles").empty();
        for (var i = 0; i < vehicles.length; i++) {
            var v = vehicles[i];
            var col = $('<div class="col-6 col-md-6 col-lg-3"></div>');
            var card = $('<article class="rn-ticket-card hover-lift p-3 h-100 justify-content-between"></article>');

            var rawImg = v.cPrimaryImage || "/assets/vehicles/placeholder-car.svg";
            var fullImg = rawImg.indexOf("/uploads/") === 0 ? ApiClient.buildUrl(rawImg) : rawImg;
            var imgEl = $('<img class="w-100 rounded border mb-2 rn-car-card-media" width="340" height="180" loading="lazy" />')
                .attr("src", fullImg)
                .attr("alt", (v.cBrand || "") + " " + (v.cModelName || ""));

            var bodyWrap = $('<div class="flex-grow-1 d-flex flex-column justify-content-between"></div>');
            var top = $("<div></div>");
            var header = $('<div class="d-flex justify-content-between align-items-center gap-1 mb-2"></div>');
            header.append($('<span class="rn-badge rn-badge-accent"></span>').text(v.categoryName || "Popular"));
            header.append($('<span class="rn-spec-chip"></span>').text(v.city || "Gujarat"));

            top.append(header);
            top.append($('<h3 class="h5 mb-1"></h3>').text((v.cBrand || "") + " " + (v.cModelName || "")));
            top.append($('<p class="small text-muted-ink mb-2 rn-car-secondary-meta"></p>').text(v.locationName || "Gujarat Hub"));

            var bottom = $("<div></div>");
            bottom.append('<div class="rn-ticket-perforation my-2"></div>');
            var priceRow = $('<div class="d-flex justify-content-between align-items-center gap-1 mb-2"></div>');
            priceRow.append($('<span class="small text-muted-ink"></span>').text("Daily"));
            priceRow.append($('<strong class="h6 fw-bold mb-0"></strong>').text(RideNowCommon.formatInr(v.dailyRate || 0)));

            var btn = $('<a class="btn-rn-primary w-100"></a>')
                .attr("href", "/Catalog/Details/" + v.cVehicleId)
                .text("View Specs & Quote");

            bottom.append(priceRow).append(btn);
            bodyWrap.append(top).append(bottom);
            card.append(imgEl).append(bodyWrap);
            col.append(card);
            host.append(col);
        }
    }

    function loadTestimonials() {
        ApiClient.get("/api/review/recent", { limit: 3 }).done(function (res) {
            if (res && res.success && Array.isArray(res.data)) {
                renderTestimonials(res.data);
            }
        });
    }

    function renderTestimonials(reviews) {
        var host = $("#lstHomeTestimonials").empty();
        if (!reviews || reviews.length === 0) {
            return;
        }

        for (var i = 0; i < reviews.length; i++) {
            var rv = reviews[i];
            var col = $('<div class="col-12 col-md-4"></div>');
            var card = $('<article class="rn-card p-3 p-md-4 h-100 d-flex flex-column justify-content-between"></article>');

            var top = $("<div></div>");
            var meta = $('<div class="rn-review-card-header"></div>');
            meta.append($('<span class="rn-badge rn-badge-success"></span>').text("Rating: " + (rv.cRating || 5) + " / 5"));
            meta.append($('<span class="rn-review-vehicle-name"></span>').text(rv.vehicleTitle || "RideNow Fleet"));

            top.append(meta);
            top.append($('<p class="small mb-3"></p>').text($.trim(rv.cComment || "")));

            var footer = $('<div class="small fw-bold pt-2 border-top"></div>').text(rv.customerName || "Verified Driver");
            card.append(top).append(footer);
            col.append(card);
            host.append(col);
        }
    }

    function bindEvents() {
        $("#btnHomeQuickSearch").on("click", function () {
            var qVal = $.trim($("#txtHomeSearch").val());
            var cityVal = hubPicker ? hubPicker.getCity() : "";
            var locVal = hubPicker ? hubPicker.getLocationId() : null;

            var params = new URLSearchParams();
            if (qVal) {
                params.set("q", qVal);
            }
            if (cityVal) {
                params.set("city", cityVal);
            }
            if (locVal) {
                params.set("locationId", String(locVal));
            }

            var qs = params.toString();
            window.location.href = qs ? ("/Catalog/Index?" + qs) : "/Catalog/Index";
        });

        $("#txtHomeSearch").on("keypress", function (e) {
            if (e.which === 13) {
                e.preventDefault();
                $("#btnHomeQuickSearch").trigger("click");
            }
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        initPage: initPage
    };
})();