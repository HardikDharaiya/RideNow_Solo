var FleetMapPage = (function () {
    var fleetMap = null;
    var markersByVehicleId = {};
    var activeTrailPolyline = null;
    var latestPositions = [];
    var selectedVehicleId = 1;
    var statusFilterCombo = null;
    var alertTypeCombo = null;
    var pollTimer = null;

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        statusFilterCombo = $("#cmbFleetStatusFilter").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "All fleet vehicles (40)", value: "All" },
                { text: "In-transit / moving now", value: "Moving" },
                { text: "Available at hubs", value: "Available" },
                { text: "In maintenance", value: "Maintenance" },
                { text: "Active alerts only", value: "Alert" }
            ],
            value: "All",
            change: function () {
                renderMarkersOnMap(latestPositions);
            }
        }).data("kendoDropDownList");

        alertTypeCombo = $("#cmbDemoAlertType").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Overspeed (128.5 km/h)", value: "Overspeed" },
                { text: "Low Fuel (11%)", value: "LowFuel" },
                { text: "Geofence Boundary Exit", value: "GeofenceExit" }
            ],
            value: "Overspeed"
        }).data("kendoDropDownList");

        initLeafletMap();
        pollLiveFleet();
        pollTimer = window.setInterval(pollLiveFleet, 5000);
    }

    function initLeafletMap() {
        if (!window.L) {
            return;
        }

        fleetMap = L.map("mapFleetLive", {
            center: [22.15, 72.35],
            zoom: 7,
            scrollWheelZoom: true
        });

        L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
            maxZoom: 18,
            attribution: "&copy; OpenStreetMap contributors"
        }).addTo(fleetMap);

        var mapEl = document.getElementById("mapFleetLive");
        if (window.ResizeObserver && mapEl) {
            var observer = new ResizeObserver(function () {
                if (fleetMap) {
                    fleetMap.invalidateSize();
                }
            });
            observer.observe(mapEl);
        }

        $(window).on("resize", function () {
            if (fleetMap) {
                fleetMap.invalidateSize();
            }
        });

        $(document).on("ridenow:themechanged", function () {
            renderMarkersOnMap(latestPositions);
        });
    }

    function resolveMarkerColor(telemetry) {
        var flag = telemetry.cStatusFlag || "Normal";
        if (flag !== "Normal") {
            return RideNowCommon.getCssVar("--color-danger") || "#A6261E";
        }
        if (telemetry.vehicleStatus === "Maintenance") {
            return RideNowCommon.getCssVar("--color-warning") || "#D48A1E";
        }
        if (telemetry.vehicleStatus === "Rented" || Number(telemetry.cSpeedKmh) > 5) {
            return RideNowCommon.getCssVar("--color-primary") || "#B94A26";
        }
        return RideNowCommon.getCssVar("--color-success") || "#3D6B4A";
    }

    function createMarkerIcon(telemetry) {
        var fillHex = resolveMarkerColor(telemetry);
        var borderHex = RideNowCommon.getCssVar("--color-paper") || "#F5EFE4";
        var isAlert = (telemetry.cStatusFlag || "Normal") !== "Normal";
        var pulseCls = isAlert ? " marker-pulse" : "";

        var wrapper = document.createElement("div");
        wrapper.className = "rn-map-pin" + pulseCls;
        wrapper.style.width = "26px";
        wrapper.style.height = "26px";
        wrapper.style.borderRadius = "50%";
        wrapper.style.backgroundColor = fillHex;
        wrapper.style.border = "3px solid " + borderHex;
        wrapper.style.boxShadow = "0 2px 8px rgba(34, 32, 24, 0.35)";
        wrapper.style.display = "flex";
        wrapper.style.alignItems = "center";
        wrapper.style.justifyContent = "center";

        var dot = document.createElement("span");
        dot.style.width = "8px";
        dot.style.height = "8px";
        dot.style.borderRadius = "50%";
        dot.style.backgroundColor = borderHex;
        wrapper.appendChild(dot);

        return L.divIcon({
            className: "rn-leaflet-custom-icon",
            html: wrapper,
            iconSize: [26, 26],
            iconAnchor: [13, 13]
        });
    }

    function animateMarkerPosition(marker, targetlat, targetlng) {
        var startLatLng = marker.getLatLng();
        if (RideNowAnimations.prefersReducedMotion()) {
            marker.setLatLng([targetlat, targetlng]);
            return;
        }

        var startTime = performance.now();
        var durationMs = 850;
        var fromLat = startLatLng.lat;
        var fromLng = startLatLng.lng;

        function stepFrame(now) {
            var elapsed = now - startTime;
            var progress = Math.min(1, elapsed / durationMs);
            var curLat = fromLat + ((targetlat - fromLat) * progress);
            var curLng = fromLng + ((targetlng - fromLng) * progress);
            marker.setLatLng([curLat, curLng]);
            if (progress < 1) {
                window.requestAnimationFrame(stepFrame);
            }
        }

        window.requestAnimationFrame(stepFrame);
    }

    function pollLiveFleet() {
        ApiClient.get("/api/fleet/live").done(function (res) {
            if (!res || !res.success || !Array.isArray(res.data)) {
                return;
            }

            latestPositions = res.data;
            $("#lblTelemetrySyncStatus").text("Live sync: " + new Date().toLocaleTimeString("en-IN"));
            updateKpiSummary(latestPositions);
            renderMarkersOnMap(latestPositions);
            renderCruiserQuickList(latestPositions);
            refreshSelectedDrawer();
        });
    }

    function updateKpiSummary(positions) {
        var total = positions.length;
        var movingCount = 0;
        var alertCount = 0;
        var fuelSum = 0;

        for (var i = 0; i < positions.length; i++) {
            var p = positions[i];
            if (Number(p.cSpeedKmh) > 5) {
                movingCount++;
            }
            if ((p.cStatusFlag || "Normal") !== "Normal") {
                alertCount++;
            }
            fuelSum += Number(p.cFuelPercent || 0);
        }

        var avgFuel = total > 0 ? Math.round(fuelSum / total) : 0;
        $("#lblKpiTrackedVehicles").text(String(total));
        $("#lblKpiActiveCruisers").text(String(movingCount));
        $("#lblKpiAlertCount").text(String(alertCount));
        $("#lblKpiAvgFuel").text(avgFuel + "%");
    }

    function matchesActiveFilter(item, filterval) {
        if (filterval === "Moving") {
            return Number(item.cSpeedKmh) > 5;
        }
        if (filterval === "Available") {
            return item.vehicleStatus === "Available" && Number(item.cSpeedKmh) <= 5;
        }
        if (filterval === "Maintenance") {
            return item.vehicleStatus === "Maintenance";
        }
        if (filterval === "Alert") {
            return (item.cStatusFlag || "Normal") !== "Normal";
        }
        return true;
    }

    function renderMarkersOnMap(positions) {
        if (!fleetMap) {
            return;
        }

        var activeFilter = statusFilterCombo ? statusFilterCombo.value() : "All";

        for (var i = 0; i < positions.length; i++) {
            var item = positions[i];
            var vid = item.cVehicleId;
            var lat = Number(item.cLatitude);
            var lng = Number(item.cLongitude);
            var visible = matchesActiveFilter(item, activeFilter);
            var existing = markersByVehicleId[vid];

            if (!visible) {
                if (existing && fleetMap.hasLayer(existing)) {
                    fleetMap.removeLayer(existing);
                }
                continue;
            }

            var tooltipLabel = (item.registrationNumber || ("Vehicle #" + vid)) + " \u2014 " + (item.cSpeedKmh || 0) + " km/h (" + (item.currentCity || "Gujarat") + ")";
            var iconObj = createMarkerIcon(item);

            if (existing) {
                existing.setIcon(iconObj);
                existing.setTooltipContent(tooltipLabel);
                animateMarkerPosition(existing, lat, lng);
                if (!fleetMap.hasLayer(existing)) {
                    existing.addTo(fleetMap);
                }
            } else {
                var newMarker = L.marker([lat, lng], { icon: iconObj })
                    .bindTooltip(tooltipLabel, { direction: "top", offset: [0, -10] })
                    .addTo(fleetMap);

                (function (capturedid) {
                    newMarker.on("click", function () {
                        selectVehicle(capturedid, true);
                    });
                })(vid);

                markersByVehicleId[vid] = newMarker;
            }
        }
    }

    function renderCruiserQuickList(positions) {
        var listHost = $("#lstFleetVehicles").empty();
        var shown = 0;

        for (var i = 0; i < positions.length; i++) {
            var p = positions[i];
            if (Number(p.cSpeedKmh) > 5 || (p.cStatusFlag || "Normal") !== "Normal") {
                var btn = $('<button type="button" class="btn-rn-outline w-100 justify-content-between py-1 px-2 small btn-select-cruiser"></button>')
                    .attr("data-vid", String(p.cVehicleId));
                var leftSpan = $('<span class="fw-semibold text-truncate"></span>').text((p.registrationNumber || "") + " \u2022 " + (p.currentCity || "Gujarat"));
                var rightBadge = $('<span class="rn-spec-chip"></span>').text(Number(p.cSpeedKmh || 0).toFixed(0) + " km/h");
                btn.append(leftSpan).append(rightBadge);
                listHost.append(btn);
                shown++;
            }
        }

        if (shown === 0) {
            listHost.append($('<span class="small text-muted-ink"></span>').text("All fleet vehicles are currently stationed at hubs."));
        }
    }

    function selectVehicle(vehicleid, panmap) {
        selectedVehicleId = vehicleid;
        refreshSelectedDrawer();

        if (panmap && fleetMap && markersByVehicleId[vehicleid]) {
            fleetMap.panTo(markersByVehicleId[vehicleid].getLatLng(), { animate: !RideNowAnimations.prefersReducedMotion() });
        }

        loadVehicleTrail(vehicleid);
    }

    function refreshSelectedDrawer() {
        var found = null;
        for (var i = 0; i < latestPositions.length; i++) {
            if (latestPositions[i].cVehicleId === selectedVehicleId) {
                found = latestPositions[i];
                break;
            }
        }
        if (!found && latestPositions.length > 0) {
            found = latestPositions[0];
            selectedVehicleId = found.cVehicleId;
        }
        if (!found) {
            return;
        }

        $("#lblDrawerPlate").text(found.registrationNumber || ("Vehicle #" + found.cVehicleId));
        $("#lblDrawerVehicleTitle").text((found.vehicleBrand || "") + " " + (found.vehicleModelName || ""));
        $("#lblDrawerCity").text((found.currentCity || "Gujarat") + " \u2022 " + (found.categoryName || "Fleet"));
        $("#lblDrawerSpeed").text(Number(found.cSpeedKmh || 0).toFixed(1) + " km/h");
        $("#lblDrawerFuel").text((found.cFuelPercent !== undefined ? found.cFuelPercent : 100) + "%");
        $("#lblDrawerOdometer").text(Number(found.cOdometerKm || 0).toLocaleString("en-IN") + " km");
        $("#lblDrawerHeading").text((found.cHeadingDegrees || 0) + " deg");
        $("#lblDrawerCoords").text(Number(found.cLatitude).toFixed(4) + ", " + Number(found.cLongitude).toFixed(4));
        $("#lblDrawerUpdated").text(RideNowCommon.formatDateTimeDisplay(found.cRecordedAt));

        var badge = $("#lblDrawerStatusBadge").removeClass("rn-badge-success rn-badge-primary rn-badge-warning rn-badge-danger");
        if ((found.cStatusFlag || "Normal") !== "Normal") {
            badge.addClass("rn-badge-danger").text("Alert: " + found.cStatusFlag);
        } else if (found.vehicleStatus === "Maintenance") {
            badge.addClass("rn-badge-warning").text("Maintenance");
        } else if (Number(found.cSpeedKmh) > 5) {
            badge.addClass("rn-badge-primary").text("In Transit");
        } else {
            badge.addClass("rn-badge-success").text(found.vehicleStatus || "Available");
        }
    }

    function loadVehicleTrail(vehicleid) {
        if (!fleetMap) {
            return;
        }

        ApiClient.get("/api/fleet/" + vehicleid + "/trail", { limit: 25 }).done(function (res) {
            if (activeTrailPolyline && fleetMap.hasLayer(activeTrailPolyline)) {
                fleetMap.removeLayer(activeTrailPolyline);
                activeTrailPolyline = null;
            }
            if (!res || !res.success || !Array.isArray(res.data) || res.data.length < 2) {
                return;
            }

            var latLngs = [];
            for (var i = 0; i < res.data.length; i++) {
                latLngs.push([Number(res.data[i].cLatitude), Number(res.data[i].cLongitude)]);
            }

            var lineColor = RideNowCommon.getCssVar("--color-accent") || "#D68C2A";
            activeTrailPolyline = L.polyline(latLngs, {
                color: lineColor,
                weight: 4,
                dashArray: "8, 6",
                opacity: 0.9
            }).addTo(fleetMap);
        });
    }

    function triggerDemoAlert() {
        var alertType = alertTypeCombo ? alertTypeCombo.value() : "Overspeed";
        $("#btnTriggerDemoAlert").prop("disabled", true);

        ApiClient.post("/api/fleet/" + selectedVehicleId + "/simulate-alert", {
            alertType: alertType
        }).done(function (res) {
            $("#btnTriggerDemoAlert").prop("disabled", false);
            if (res && res.success) {
                RideNowCommon.showToast("Fleet telemetry alert (" + alertType + ") published to RabbitMQ.", "warning");
                pollLiveFleet();
                window.setTimeout(function () {
                    RideNowCommon.pollUnreadNotifications();
                }, 1500);
            }
        }).fail(function (jqxhr) {
            $("#btnTriggerDemoAlert").prop("disabled", false);
            RideNowCommon.showToast(ApiClient.extractErrorMessage(jqxhr), "error");
        });
    }

    function bindEvents() {
        $("#btnRefreshFleetNow").on("click", function () {
            pollLiveFleet();
        });

        $("#btnCenterGujarat").on("click", function () {
            if (fleetMap) {
                fleetMap.setView([22.15, 72.35], 7);
            }
        });

        $("#btnTriggerDemoAlert").on("click", function () {
            triggerDemoAlert();
        });

        $("#lstFleetVehicles").on("click", ".btn-select-cruiser", function () {
            var vid = parseInt($(this).attr("data-vid"), 10);
            if (vid) {
                selectVehicle(vid, true);
            }
        });

        $(window).on("beforeunload", function () {
            if (pollTimer) {
                window.clearInterval(pollTimer);
            }
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        pollLiveFleet: pollLiveFleet
    };
})();