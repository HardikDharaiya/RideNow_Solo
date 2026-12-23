var VehicleDetailsPage = (function () {
    var vehicleId = 1;
    var currentVehicle = null;
    var pickupPicker = null;
    var returnPicker = null;
    var gallerySwiper = null;

    function initPage() {
        var rawId = $("#secVehicleDetails").attr("data-vehicle-id");
        vehicleId = parseInt(rawId, 10) || 1;

        var now = new Date();
        var defaultPickup = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1, 10, 0, 0);
        var defaultReturn = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 3, 10, 0, 0);

        if ($.fn.kendoDateTimePicker) {
            pickupPicker = $("#txtQuotePickup").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                min: now,
                value: defaultPickup,
                change: function () {
                    calculateLiveQuote();
                }
            }).data("kendoDateTimePicker");

            returnPicker = $("#txtQuoteReturn").kendoDateTimePicker({
                format: "yyyy-MM-dd HH:mm",
                min: defaultPickup,
                value: defaultReturn,
                change: function () {
                    calculateLiveQuote();
                }
            }).data("kendoDateTimePicker");
        }

        loadVehicleDetails();
        loadVehicleReviews();
    }

    function loadVehicleDetails() {
        ApiClient.get("/api/vehicle/" + vehicleId).done(function (res) {
            if (!res || !res.success || !res.data) {
                return;
            }
            currentVehicle = res.data;
            renderVehicleInfo(currentVehicle);
            calculateLiveQuote();
        }).fail(function (jqxhr) {
            $("#lblQuoteAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function renderVehicleInfo(v) {
        $("#lblDetailCategoryBadge").text(v.categoryName || "Fleet");
        $("#lblDetailStatusBadge").text(v.cStatus || "Available");
        $("#lblVehicleTitle").text((v.cBrand || "") + " " + (v.cModelName || ""));
        $("#lblVehicleSubtitle").text((v.locationName || "") + " (" + (v.city || "Gujarat") + ") • " + (v.cManufactureYear || 2024) + " • " + (v.cColor || ""));
        $("#lblPlateBadge").text(v.cRegistrationNumber || "GJ-05");
        $("#lblAvgRatingText").text((v.avgRating && v.avgRating > 0 ? Number(v.avgRating).toFixed(1) : "5.0") + " / 5.0");

        $("#lblRateHourly").text(RideNowCommon.formatInr(v.hourlyRate) + "/hr");
        $("#lblRateDaily").text(RideNowCommon.formatInr(v.dailyRate) + "/day");
        $("#lblRateWeekly").text(RideNowCommon.formatInr(v.weeklyRate) + "/wk");
        $("#lblIncludedKm").text((v.includedKmPerDay || 250) + " km/day (Extra: " + RideNowCommon.formatInr(v.extraKmRate || 12) + "/km)");

        var slidesContainer = $("#lstGallerySlides").empty();
        var images = Array.isArray(v.galleryImages) && v.galleryImages.length > 0
            ? v.galleryImages
            : [{ cImagePath: v.cPrimaryImage || "/assets/vehicles/placeholder-car.svg", cCaption: v.cBrand + " " + v.cModelName }];

        for (var i = 0; i < images.length; i++) {
            var imgItem = images[i];
            var rawPath = imgItem.cImagePath || "/assets/vehicles/placeholder-car.svg";
            var fullImgUrl = rawPath.indexOf("/uploads/") === 0 ? ApiClient.buildUrl(rawPath) : rawPath;
            var slideDiv = $('<div class="swiper-slide text-center bg-light p-2"></div>');
            var imgEl = $('<img class="w-100 rounded" width="640" height="360" style="max-height:360px;object-fit:contain;" />')
                .attr("src", fullImgUrl)
                .attr("alt", imgItem.cCaption || (v.cBrand + " " + v.cModelName));
            slideDiv.append(imgEl);
            slidesContainer.append(slideDiv);
        }

        if (window.Swiper) {
            if (gallerySwiper) {
                gallerySwiper.destroy(true, true);
            }
            gallerySwiper = new Swiper("#swpVehicleGallery", {
                loop: images.length > 1,
                pagination: { el: ".swiper-pagination", clickable: true },
                navigation: { nextEl: ".swiper-button-next", prevEl: ".swiper-button-prev" }
            });
        }

        var specs = {};
        try {
            specs = v.cSpecs ? JSON.parse(v.cSpecs) : {};
        } catch (err) {
            specs = {};
        }

        var specContainer = $("#lstSpecChips").empty();
        specContainer.append($('<span class="rn-spec-chip"></span>').text("Transmission: " + (specs.transmission || "Automatic")));
        specContainer.append($('<span class="rn-spec-chip"></span>').text("Powertrain: " + (specs.fuelType || "Petrol")));
        specContainer.append($('<span class="rn-spec-chip"></span>').text("Seating: " + (specs.seats || 5) + " Passengers"));
        specContainer.append($('<span class="rn-spec-chip"></span>').text("Luggage: " + (specs.luggageBags || 3) + " Bags"));
        specContainer.append($('<span class="rn-spec-chip"></span>').text("Efficiency: " + (specs.mileageKmpl || 18.5) + " km/l"));
        specContainer.append($('<span class="rn-spec-chip"></span>').text("Output: " + (specs.horsepower || 115) + " BHP"));
        specContainer.append($('<span class="rn-spec-chip"></span>').text("Odometer: " + Number(v.cMileageKm || 0).toLocaleString("en-IN") + " km"));

        var features = [];
        try {
            features = v.cFeatures ? JSON.parse(v.cFeatures) : [];
        } catch (err) {
            features = [];
        }

        var featContainer = $("#lstFeatureBadges").empty();
        for (var f = 0; f < features.length; f++) {
            featContainer.append($('<span class="rn-badge rn-badge-accent"></span>').text(features[f]));
        }
    }

    function loadVehicleReviews() {
        var container = $("#lstVehicleReviews").empty();
        ApiClient.get("/api/review/vehicle/" + vehicleId).done(function (res) {
            if (res && res.success && Array.isArray(res.data) && res.data.length > 0) {
                $("#lblReviewCountBadge").text(res.data.length + (res.data.length === 1 ? " review" : " reviews"));
                for (var i = 0; i < res.data.length; i++) {
                    var rv = res.data[i];
                    var card = $('<div class="p-3 rounded border"></div>');
                    var header = $('<div class="d-flex justify-content-between align-items-center mb-1"></div>');
                    header.append($('<strong class="small"></strong>').text(rv.customerName || "Verified Driver"));
                    header.append($('<span class="rn-spec-chip"></span>').text("Rating: " + (rv.cRating || 5) + " / 5"));
                    var commentP = $('<p class="small mb-0 text-muted-ink"></p>').text(rv.cComment || "");
                    card.append(header).append(commentP);
                    container.append(card);
                }
            } else {
                renderDefaultReviewPlaceholder(container);
            }
        }).fail(function () {
            renderDefaultReviewPlaceholder(container);
        });
    }

    function renderDefaultReviewPlaceholder(container) {
        $("#lblReviewCountBadge").text("Verified Fleet");
        var emptyMsg = $('<p class="small text-muted-ink mb-0"></p>')
            .text("Every RideNow vehicle passes a 12-point pre-rental inspection across our Gujarat hubs.");
        container.append(emptyMsg);
    }

    function calculateLiveQuote() {
        $("#lblQuoteAlert").addClass("d-none").text("");
        if (!currentVehicle) {
            return;
        }

        var pickupDate = pickupPicker ? pickupPicker.value() : new Date(Date.now() + 86400000);
        var returnDate = returnPicker ? returnPicker.value() : new Date(Date.now() + 259200000);

        if (!(pickupDate instanceof Date) || !(returnDate instanceof Date) || returnDate <= pickupDate) {
            $("#lblQuoteAlert").text(RideNowMessages.bookingDatesOutOfOrder).removeClass("d-none");
            return;
        }

        var rentalTier = $(".rdo-rental-tier:checked").val() || "Daily";
        var promoCode = $.trim($("#txtPromoCode").val()).toUpperCase() || null;

        ApiClient.post("/api/pricing/quote", {
            vehicleId: vehicleId,
            pickupTimestamp: pickupDate.toISOString(),
            returnTimestamp: returnDate.toISOString(),
            rentalType: rentalTier,
            promoCode: promoCode,
            extrasAmount: 0
        }).done(function (res) {
            if (res && res.success && res.data) {
                renderServerQuote(res.data);
            } else {
                renderClientSideEstimate(pickupDate, returnDate, rentalTier, promoCode);
            }
        }).fail(function () {
            renderClientSideEstimate(pickupDate, returnDate, rentalTier, promoCode);
        });
    }

    function renderServerQuote(q) {
        $("#lblQuoteDuration").text(q.cDurationDays + " day(s) (" + q.cDurationHours + " hrs)");
        $("#lblQuoteMultiplier").text(Number(q.cAppliedMultiplier || 1).toFixed(2) + "x");
        $("#lblQuoteAdjustedBase").text(RideNowCommon.formatInr(q.cAdjustedBaseRate));
        $("#lblQuoteDiscount").text("- " + RideNowCommon.formatInr(q.cDiscountAmount));
        $("#lblQuoteGst").text(RideNowCommon.formatInr(q.cGstAmount));
        $("#lblQuoteDeposit").text(RideNowCommon.formatInr(q.cDepositAmount));
        $("#lblQuoteGrandTotal").text(RideNowCommon.formatInr(q.cTotalAmount));
    }

    function renderClientSideEstimate(pickupDate, returnDate, rentalTier, promoCode) {
        var diffHours = Math.max(1, Math.ceil((returnDate.getTime() - pickupDate.getTime()) / 3600000));
        var diffDays = Math.max(1, Math.ceil(diffHours / 24));
        var rawBase = 0;

        if (rentalTier === "Hourly" && diffHours < 24) {
            rawBase = diffHours * (currentVehicle.hourlyRate || 150);
        } else if (rentalTier === "LongTerm" || diffDays >= 7) {
            var weeks = Math.floor(diffDays / 7);
            var remDays = diffDays % 7;
            rawBase = (weeks * (currentVehicle.weeklyRate || 10000)) + (remDays * (currentVehicle.dailyRate || 1500));
        } else {
            rawBase = diffDays * (currentVehicle.dailyRate || 1500);
        }

        var dayOfWeek = pickupDate.getDay();
        var multiplier = (dayOfWeek === 0 || dayOfWeek === 6) ? 1.12 : 1.00;
        var adjustedBase = Math.round(rawBase * multiplier * 100) / 100;

        var discount = 0;
        if (promoCode === "GUJARAT10" && adjustedBase >= 2500) {
            discount = Math.min(Math.round(adjustedBase * 0.10 * 100) / 100, 1500);
        } else if (promoCode === "SURATFIRST" && adjustedBase >= 1800) {
            discount = Math.min(Math.round(adjustedBase * 0.15 * 100) / 100, 1200);
        }

        var taxable = Math.max(0, adjustedBase - discount);
        var gst = Math.round(taxable * 0.18 * 100) / 100;
        var depositPct = (currentVehicle.depositPercent || 15) / 100.0;
        var deposit = Math.round(adjustedBase * depositPct * 100) / 100;
        var total = taxable + gst + deposit;

        renderServerQuote({
            cDurationDays: diffDays,
            cDurationHours: diffHours,
            cAppliedMultiplier: multiplier,
            cAdjustedBaseRate: adjustedBase,
            cDiscountAmount: discount,
            cGstAmount: gst,
            cDepositAmount: deposit,
            cTotalAmount: total
        });
    }

    function bindEvents() {
        $(".rdo-rental-tier").on("change", function () {
            calculateLiveQuote();
        });

        $("#btnRecalculateQuote").on("click", function () {
            calculateLiveQuote();
        });

        $("#btnProceedToWizard").on("click", function () {
            var pickupDate = pickupPicker ? pickupPicker.value() : new Date(Date.now() + 86400000);
            var returnDate = returnPicker ? returnPicker.value() : new Date(Date.now() + 259200000);
            var rentalTier = $(".rdo-rental-tier:checked").val() || "Daily";
            var promoCode = $.trim($("#txtPromoCode").val()).toUpperCase();

            var query = "?vehicleId=" + encodeURIComponent(String(vehicleId))
                + "&pickupUtc=" + encodeURIComponent(pickupDate.toISOString())
                + "&returnUtc=" + encodeURIComponent(returnDate.toISOString())
                + "&rentalType=" + encodeURIComponent(rentalTier);
            if (promoCode) {
                query += "&promoCode=" + encodeURIComponent(promoCode);
            }
            window.location.href = "/Booking/Wizard" + query;
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        calculateLiveQuote: calculateLiveQuote
    };
})();