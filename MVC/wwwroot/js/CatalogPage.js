var CatalogPage = (function () {
    var hubPicker = null;
    var sortCombo = null;
    var minSeatsCombo = null;
    var pickupPicker = null;
    var returnPicker = null;
    var priceSlider = null;
    var categoriesMaster = [];
    var currentPage = 1;
    var pageSize = 9;
    var totalItems = 0;
    var selectedCategoryId = null;
    var selectedTransmission = "";
    var selectedFuelType = "";
    var suggestTimer = null;

    function initWidgets() {
        var now = new Date();
        var defaultPickup = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1, 10, 0, 0);
        var defaultReturn = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 3, 10, 0, 0);

        RideNowCommon.initCollapsibleFilter("#btnToggleCatalogFilters", "#pnlCatalogFacetBody", true);
        RideNowCommon.initViewModeToggle(
            "rn_catalog_view_mode",
            "#lstVehicleCards",
            "#btnCatalogViewGrid",
            "#btnCatalogViewList",
            "grid"
        );

        hubPicker = $("#clpCatalogHub").kendoCityLocationPicker({
            cityPlaceholder: "All Gujarat cities",
            locationPlaceholder: "All pickup hubs",
            change: function () {
                currentPage = 1;
                executeSearch();
            }
        }).data("kendoCityLocationPicker");

        sortCombo = $("#cmbSortBy").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Best match / Daily rate (low)", value: "price_asc" },
                { text: "Daily rate (high to low)", value: "price_desc" },
                { text: "Customer rating (highest)", value: "rating_desc" },
                { text: "Manufacture year (newest)", value: "year_desc" }
            ],
            value: "price_asc",
            change: function () {
                currentPage = 1;
                executeSearch();
            }
        }).data("kendoDropDownList");

        minSeatsCombo = $("#cmbMinSeats").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Any seating capacity", value: "" },
                { text: "5+ passengers", value: "5" },
                { text: "6+ passengers", value: "6" },
                { text: "7+ passengers (SUV / Van)", value: "7" }
            ],
            value: "",
            change: function () {
                currentPage = 1;
                executeSearch();
            }
        }).data("kendoDropDownList");

        if ($.fn.kendoDateTimePicker) {
            pickupPicker = $("#txtPickupDateTime").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                min: now,
                value: defaultPickup
            }).data("kendoDateTimePicker");

            returnPicker = $("#txtReturnDateTime").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                min: defaultPickup,
                value: defaultReturn
            }).data("kendoDateTimePicker");
        }

        if ($.fn.kendoRangeSlider) {
            priceSlider = $("#rngPriceSlider").kendoRangeSlider({
                min: 1000,
                max: 6500,
                smallStep: 250,
                largeStep: 1500,
                tickPlacement: "none",
                selectionStart: 1000,
                selectionEnd: 6500,
                slide: function (e) {
                    updatePriceRangeLabel(e.value[0], e.value[1]);
                },
                change: function (e) {
                    updatePriceRangeLabel(e.value[0], e.value[1]);
                    currentPage = 1;
                    executeSearch();
                }
            }).data("kendoRangeSlider");
        }

        applyUrlQueryParams();
        loadCategoriesMaster();
    }

    function applyUrlQueryParams() {
        var params = new URLSearchParams(window.location.search);
        var qParam = params.get("q");
        var catParam = params.get("categoryId");
        var cityParam = params.get("city");
        var locParam = params.get("locationId");

        if (qParam) {
            $("#txtSearchQuery").val(qParam);
        }
        if (catParam) {
            var parsedCat = parseInt(catParam, 10);
            if (!isNaN(parsedCat) && parsedCat > 0) {
                selectedCategoryId = parsedCat;
            }
        }
        if (hubPicker && (cityParam || locParam)) {
            window.setTimeout(function () {
                hubPicker.setValues(cityParam || "", locParam ? parseInt(locParam, 10) : null);
            }, 350);
        }
    }

    function updatePriceRangeLabel(minval, maxval) {
        $("#lblPriceRangeDisplay").text("INR " + Number(minval).toLocaleString("en-IN") + " - INR " + Number(maxval).toLocaleString("en-IN"));
    }

    function loadCategoriesMaster() {
        ApiClient.get("/api/category").done(function (res) {
            if (res && res.success && Array.isArray(res.data)) {
                categoriesMaster = res.data;
            }
            executeSearch();
        }).fail(function () {
            executeSearch();
        });
    }

    function executeSearch() {
        $("#lstSkeletonLoader").removeClass("d-none");
        $("#lstVehicleCards").addClass("d-none");
        $("#lblEmptyCatalogState").addClass("d-none");

        var priceBounds = priceSlider ? priceSlider.value() : [1000, 6500];
        var pickupVal = pickupPicker ? pickupPicker.value() : null;
        var returnVal = returnPicker ? returnPicker.value() : null;

        var queryParams = {
            q: $.trim($("#txtSearchQuery").val()) || null,
            categoryId: selectedCategoryId || null,
            city: hubPicker ? (hubPicker.getCity() || null) : null,
            locationId: hubPicker ? hubPicker.getLocationId() : null,
            transmission: selectedTransmission || null,
            fuelType: selectedFuelType || null,
            minSeats: minSeatsCombo && minSeatsCombo.value() ? parseInt(minSeatsCombo.value(), 10) : null,
            minPrice: priceBounds[0],
            maxPrice: priceBounds[1],
            pickupUtc: pickupVal instanceof Date ? pickupVal.toISOString() : null,
            returnUtc: returnVal instanceof Date ? returnVal.toISOString() : null,
            sortBy: sortCombo ? sortCombo.value() : "price_asc",
            page: currentPage,
            pageSize: pageSize
        };

        ApiClient.get("/api/search/vehicles", queryParams).done(function (res) {
            $("#lstSkeletonLoader").addClass("d-none");

            if (!res || !res.success || !res.data) {
                $("#lblEmptyCatalogState").removeClass("d-none");
                return;
            }

            var payload = res.data;
            var vehicles = Array.isArray(payload.data) ? payload.data : [];
            totalItems = typeof payload.total === "number" ? payload.total : vehicles.length;

            $("#lblTotalMatchesBadge").text(totalItems + (totalItems === 1 ? " car" : " cars"));
            if (payload.searchEngine === "elasticsearch") {
                $("#lblSearchEngineBadge").text("Elasticsearch 8.3.2 Active (" + totalItems + " matches)");
            } else {
                $("#lblSearchEngineBadge").text("PostgreSQL Availability Engine (" + totalItems + " matches)");
            }

            renderFacets(payload.facets || {});
            renderVehicleCards(vehicles);
            updatePaginationControls();
        }).fail(function (jqxhr) {
            $("#lstSkeletonLoader").addClass("d-none");
            $("#lblEmptyCatalogState").removeClass("d-none");
            RideNowCommon.showToast(ApiClient.extractErrorMessage(jqxhr), "error");
        });
    }

    function renderFacets(facets) {
        var catBuckets = facets.categories || {};
        var trBuckets = facets.transmissions || {};
        var fuelBuckets = facets.fuelTypes || {};

        var catContainer = $("#lstCategoryFacets").empty();
        for (var i = 0; i < categoriesMaster.length; i++) {
            var cat = categoriesMaster[i];
            var cnt = catBuckets[cat.cCategoryName] !== undefined ? catBuckets[cat.cCategoryName] : "";
            var isCatChecked = selectedCategoryId === cat.cCategoryId;
            var catRow = $('<div class="d-flex justify-content-between align-items-center gap-2"></div>');
            var catCheckWrap = $('<div class="form-check"></div>');
            var catInput = $('<input type="radio" class="form-check-input rdo-facet-category" name="rdoFacetCategory" />')
                .attr("id", "rdoCat_" + cat.cCategoryId)
                .val(String(cat.cCategoryId))
                .prop("checked", isCatChecked);
            var catLabel = $('<label class="form-check-label"></label>')
                .attr("for", "rdoCat_" + cat.cCategoryId)
                .text(cat.cCategoryName);
            catCheckWrap.append(catInput).append(catLabel);
            catRow.append(catCheckWrap);
            if (cnt !== "") {
                catRow.append($('<span class="rn-spec-chip"></span>').text(String(cnt)));
            }
            catContainer.append(catRow);
        }

        var transOptions = ["Automatic", "Manual"];
        var trContainer = $("#lstTransmissionFacets").empty();
        for (var t = 0; t < transOptions.length; t++) {
            var trName = transOptions[t];
            var trCnt = trBuckets[trName] !== undefined ? trBuckets[trName] : "";
            var trRow = $('<div class="d-flex justify-content-between align-items-center gap-2"></div>');
            var trWrap = $('<div class="form-check"></div>');
            var trInput = $('<input type="radio" class="form-check-input rdo-facet-transmission" name="rdoFacetTrans" />')
                .attr("id", "rdoTrans_" + trName)
                .val(trName)
                .prop("checked", selectedTransmission === trName);
            var trLabel = $('<label class="form-check-label"></label>')
                .attr("for", "rdoTrans_" + trName)
                .text(trName);
            trWrap.append(trInput).append(trLabel);
            trRow.append(trWrap);
            if (trCnt !== "") {
                trRow.append($('<span class="rn-spec-chip"></span>').text(String(trCnt)));
            }
            trContainer.append(trRow);
        }

        var fuelOptions = ["Petrol", "Diesel", "Electric", "Hybrid", "CNG"];
        var fuelContainer = $("#lstFuelFacets").empty();
        for (var f = 0; f < fuelOptions.length; f++) {
            var flName = fuelOptions[f];
            var flCnt = fuelBuckets[flName] !== undefined ? fuelBuckets[flName] : "";
            var flRow = $('<div class="d-flex justify-content-between align-items-center gap-2"></div>');
            var flWrap = $('<div class="form-check"></div>');
            var flInput = $('<input type="radio" class="form-check-input rdo-facet-fuel" name="rdoFacetFuel" />')
                .attr("id", "rdoFuel_" + flName)
                .val(flName)
                .prop("checked", selectedFuelType === flName);
            var flLabel = $('<label class="form-check-label"></label>')
                .attr("for", "rdoFuel_" + flName)
                .text(flName);
            flWrap.append(flInput).append(flLabel);
            flRow.append(flWrap);
            if (flCnt !== "") {
                flRow.append($('<span class="rn-spec-chip"></span>').text(String(flCnt)));
            }
            fuelContainer.append(flRow);
        }
    }

    function renderVehicleCards(vehicles) {
        var container = $("#lstVehicleCards").empty();

        if (!vehicles || vehicles.length === 0) {
            $("#lblEmptyCatalogState").removeClass("d-none");
            return;
        }

        $("#lstVehicleCards").removeClass("d-none");

        for (var i = 0; i < vehicles.length; i++) {
            var v = vehicles[i];
            var specs = {};
            try {
                specs = v.cSpecs ? JSON.parse(v.cSpecs) : {};
            } catch (err) {
                specs = {};
            }

            var col = $('<div class="col-6 col-md-6 col-xl-4"></div>');
            var card = $('<article class="rn-ticket-card hover-lift h-100 p-3 justify-content-between"></article>');

            var imgPath = v.cPrimaryImage || "/assets/vehicles/placeholder-car.svg";
            var fullImgUrl = imgPath.indexOf("/uploads/") === 0 ? ApiClient.buildUrl(imgPath) : imgPath;
            var imgEl = $('<img class="w-100 rounded border mb-2 rn-car-card-media" width="360" height="190" loading="lazy" />')
                .attr("src", fullImgUrl)
                .attr("alt", (v.cBrand || "") + " " + (v.cModelName || ""));

            var bodyWrap = $('<div class="flex-grow-1 d-flex flex-column justify-content-between min-w-0"></div>');
            var topWrap = $("<div></div>");
            var badgeBar = $('<div class="d-flex justify-content-between align-items-center gap-1 mb-2"></div>');
            badgeBar.append($('<span class="rn-badge rn-badge-secondary"></span>').text(v.categoryName || "Fleet"));
            badgeBar.append($('<span class="rn-spec-chip"></span>').text(v.city || "Gujarat"));

            var titleEl = $('<h3 class="h5 mb-1"></h3>').text((v.cBrand || "") + " " + (v.cModelName || ""));
            var subEl = $('<p class="small text-muted-ink mb-2 rn-car-secondary-meta"></p>').text((v.locationName || "") + " \u2022 " + (v.cManufactureYear || 2024));

            var chipsWrap = $('<div class="d-flex flex-wrap gap-1 mb-2"></div>');
            chipsWrap.append($('<span class="rn-spec-chip"></span>').text(specs.transmission || "Automatic"));
            chipsWrap.append($('<span class="rn-spec-chip"></span>').text(specs.fuelType || "Petrol"));
            chipsWrap.append($('<span class="rn-spec-chip"></span>').text((specs.seats || 5) + " Seats"));
            chipsWrap.append($('<span class="rn-spec-chip rn-car-secondary-meta"></span>').text((specs.luggageBags || 3) + " Bags"));

            topWrap.append(badgeBar).append(titleEl).append(subEl).append(chipsWrap);

            var bottomWrap = $("<div></div>");
            bottomWrap.append('<div class="rn-ticket-perforation my-2"></div>');

            var priceRow = $('<div class="d-flex justify-content-between align-items-end gap-1 mb-2"></div>');
            var dailyCol = $("<div></div>");
            dailyCol.append('<div class="small text-muted-ink">Daily</div>');
            dailyCol.append($('<div class="h6 fw-bold mb-0"></div>').text(RideNowCommon.formatInr(v.dailyRate)));
            var hourlyCol = $('<div class="text-end rn-car-secondary-meta"></div>');
            hourlyCol.append('<div class="small text-muted-ink">Hourly</div>');
            hourlyCol.append($('<div class="small fw-semibold"></div>').text(RideNowCommon.formatInr(v.hourlyRate) + "/hr"));
            priceRow.append(dailyCol).append(hourlyCol);

            var detailUrl = "/Catalog/Details/" + v.cVehicleId;
            var btnView = $('<a class="btn-rn-primary w-100"></a>')
                .attr("href", detailUrl)
                .attr("id", "lnkViewVehicle_" + v.cVehicleId)
                .text("Specs & Quote");

            bottomWrap.append(priceRow).append(btnView);
            bodyWrap.append(topWrap).append(bottomWrap);
            card.append(imgEl).append(bodyWrap);
            col.append(card);
            container.append(col);
        }
    }

    function updatePaginationControls() {
        var totalPages = Math.max(1, Math.ceil(totalItems / pageSize));
        $("#lblPageSummary").text("Page " + currentPage + " of " + totalPages + " (" + totalItems + " total vehicles)");
        $("#btnPrevPage").prop("disabled", currentPage <= 1);
        $("#btnNextPage").prop("disabled", currentPage >= totalPages);
    }

    function fetchAutocomplete(prefixtext) {
        if (!prefixtext || prefixtext.length < 2) {
            $("#lstAutocompleteSuggestions").addClass("d-none").empty();
            return;
        }

        ApiClient.get("/api/search/suggest", { prefix: prefixtext, limit: 6 }).done(function (res) {
            var box = $("#lstAutocompleteSuggestions").empty();
            if (!res || !res.success || !Array.isArray(res.data) || res.data.length === 0) {
                box.addClass("d-none");
                return;
            }

            for (var i = 0; i < res.data.length; i++) {
                var suggestionText = res.data[i];
                var itemBtn = $('<button type="button" class="btn-rn-outline w-100 text-start mb-1 py-1 px-2 small btn-suggest-item"></button>')
                    .text(suggestionText)
                    .attr("data-val", suggestionText);
                box.append(itemBtn);
            }
            box.removeClass("d-none");
        });
    }

    function resetAllFilters() {
        $("#txtSearchQuery").val("");
        selectedCategoryId = null;
        selectedTransmission = "";
        selectedFuelType = "";
        currentPage = 1;

        if (hubPicker) {
            hubPicker.setValues("", null);
        }
        if (sortCombo) {
            sortCombo.value("price_asc");
        }
        if (minSeatsCombo) {
            minSeatsCombo.value("");
        }
        if (priceSlider) {
            priceSlider.value([1000, 6500]);
            updatePriceRangeLabel(1000, 6500);
        }

        executeSearch();
    }

    function bindEvents() {
        $("#btnSearchCatalog").on("click", function () {
            currentPage = 1;
            $("#lstAutocompleteSuggestions").addClass("d-none");
            executeSearch();
        });

        $("#btnResetFilters, #btnEmptyResetFilters").on("click", function () {
            resetAllFilters();
        });

        $("#txtSearchQuery").on("input", function () {
            var val = $.trim($(this).val());
            if (suggestTimer) {
                window.clearTimeout(suggestTimer);
            }
            suggestTimer = window.setTimeout(function () {
                fetchAutocomplete(val);
            }, 220);
        });

        $("#txtSearchQuery").on("keypress", function (e) {
            if (e.which === 13) {
                e.preventDefault();
                currentPage = 1;
                $("#lstAutocompleteSuggestions").addClass("d-none");
                executeSearch();
            }
        });

        $(document).on("click", ".btn-suggest-item", function () {
            var chosen = $(this).attr("data-val") || "";
            var modelPart = chosen.split("(")[0];
            $("#txtSearchQuery").val($.trim(modelPart));
            $("#lstAutocompleteSuggestions").addClass("d-none");
            currentPage = 1;
            executeSearch();
        });

        $(document).on("click", function (e) {
            if ($(e.target).closest("#txtSearchQuery, #lstAutocompleteSuggestions").length === 0) {
                $("#lstAutocompleteSuggestions").addClass("d-none");
            }
        });

        $("#lstCategoryFacets").on("change", ".rdo-facet-category", function () {
            selectedCategoryId = parseInt($(this).val(), 10) || null;
            currentPage = 1;
            executeSearch();
        });

        $("#lstTransmissionFacets").on("change", ".rdo-facet-transmission", function () {
            selectedTransmission = $(this).val() || "";
            currentPage = 1;
            executeSearch();
        });

        $("#lstFuelFacets").on("change", ".rdo-facet-fuel", function () {
            selectedFuelType = $(this).val() || "";
            currentPage = 1;
            executeSearch();
        });

        $("#btnPrevPage").on("click", function () {
            if (currentPage > 1) {
                currentPage--;
                executeSearch();
            }
        });

        $("#btnNextPage").on("click", function () {
            currentPage++;
            executeSearch();
        });
    }

    $(function () {
        initWidgets();
        bindEvents();
    });

    return {
        executeSearch: executeSearch,
        resetAllFilters: resetAllFilters
    };
})();