var InspectionPage = (function () {
    var inspGrid = null;
    var inspWindow = null;
    var compareWindow = null;
    var filterTypeCombo = null;
    var filterSeverityCombo = null;
    var bookingCombo = null;
    var typeCombo = null;
    var partCombo = null;
    var severityCombo = null;
    var bookingsCache = [];
    var pendingDamages = [];

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        filterTypeCombo = $("#cmbFilterInspType").kendoDropDownList({
            optionLabel: "All inspection stages",
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Check-Out (Pre-Rental)", value: "CheckOut" },
                { text: "Check-In (Post-Rental)", value: "CheckIn" }
            ]
        }).data("kendoDropDownList");

        filterSeverityCombo = $("#cmbFilterSeverity").kendoDropDownList({
            optionLabel: "All damage severities",
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Minor Damage", value: "Minor" },
                { text: "Major Damage", value: "Major" },
                { text: "Critical Damage", value: "Critical" }
            ]
        }).data("kendoDropDownList");

        bookingCombo = $("#cmbInspBooking").kendoDropDownList({
            optionLabel: "Select reservation",
            dataTextField: "displayLabel",
            dataValueField: "cBookingId",
            dataSource: []
        }).data("kendoDropDownList");

        typeCombo = $("#cmbInspType").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Check-Out (Pre-Rental Baseline)", value: "CheckOut" },
                { text: "Check-In (Post-Rental Return)", value: "CheckIn" }
            ],
            value: "CheckOut"
        }).data("kendoDropDownList");

        partCombo = $("#cmbVehiclePart").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Front Bumper", value: "Front Bumper" },
                { text: "Rear Bumper", value: "Rear Bumper" },
                { text: "Left Front Door", value: "Left Front Door" },
                { text: "Right Front Door", value: "Right Front Door" },
                { text: "Windshield", value: "Windshield" },
                { text: "Hood / Bonnet", value: "Hood / Bonnet" },
                { text: "Alloy Wheel / Tire", value: "Alloy Wheel / Tire" },
                { text: "Interior Cabin", value: "Interior Cabin" }
            ],
            value: "Front Bumper"
        }).data("kendoDropDownList");

        severityCombo = $("#cmbDamageSeverity").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Minor", value: "Minor" },
                { text: "Major", value: "Major" },
                { text: "Critical", value: "Critical" }
            ],
            value: "Minor"
        }).data("kendoDropDownList");

        inspWindow = $("#wndInspectionForm").removeClass("d-none").kendoWindow({
            title: "Record Vehicle Check-Out / Check-In Inspection",
            modal: true,
            visible: false,
            resizable: false,
            width: "780px",
            actions: ["Close"]
        }).data("kendoWindow");

        compareWindow = $("#wndInspectionCompare").removeClass("d-none").kendoWindow({
            title: "Side-by-Side Check-Out vs. Check-In Accountability Comparison",
            modal: true,
            visible: false,
            resizable: false,
            width: "820px",
            actions: ["Close"]
        }).data("kendoWindow");

        loadRecentBookings();
        initGrid();
    }

    function loadRecentBookings() {
        ApiClient.get("/api/booking/all", { page: 1, pageSize: 40 }).done(function (res) {
            if (res && res.success && res.data && Array.isArray(res.data.data) && bookingCombo) {
                bookingsCache = res.data.data;
                var items = [];
                for (var i = 0; i < bookingsCache.length; i++) {
                    var b = bookingsCache[i];
                    items.push({
                        cBookingId: b.cBookingId,
                        cVehicleId: b.cVehicleId,
                        displayLabel: b.cBookingReference + " — " + b.vehicleBrand + " " + b.vehicleModelName + " (" + b.customerName + ")"
                    });
                }
                bookingCombo.dataSource.data(items);
            }
        });
    }

    function initGrid() {
        inspGrid = $("#dgridInspections").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var q = {
                            page: options.data.page || 1,
                            pageSize: options.data.pageSize || 10,
                            inspectionType: filterTypeCombo && filterTypeCombo.value() ? filterTypeCombo.value() : null,
                            severity: filterSeverityCombo && filterSeverityCombo.value() ? filterSeverityCombo.value() : null
                        };
                        ApiClient.get("/api/inspection", q).done(function (res) {
                            if (res && res.success && res.data) {
                                options.success(res.data);
                            } else {
                                options.success({ data: [], total: 0 });
                            }
                        }).fail(function () {
                            options.success({ data: [], total: 0 });
                        });
                    }
                },
                schema: {
                    data: "data",
                    total: "total",
                    model: { id: "cInspectionId" }
                },
                pageSize: 10,
                serverPaging: true
            },
            pageable: {
                refresh: true,
                pageSizes: [10, 20],
                buttonCount: 5
            },
            scrollable: false,
            columns: [
                {
                    field: "bookingReference",
                    title: "Reservation",
                    width: 160,
                    template: '<span class="fw-bold font-monospace small">#: bookingReference #</span>'
                },
                {
                    field: "vehicleTitle",
                    title: "Vehicle & Plate",
                    template: '<div class="fw-bold">#: vehicleTitle #</div><div class="small font-monospace text-muted-ink">#: registrationNumber #</div>'
                },
                {
                    field: "cInspectionType",
                    title: "Stage",
                    width: 115,
                    template: function (d) {
                        var isOut = d.cInspectionType === "CheckOut";
                        var cls = isOut ? "rn-badge-primary" : "rn-badge-accent";
                        return '<span class="rn-badge ' + cls + '">' + kendo.htmlEncode(d.cInspectionType) + "</span>";
                    }
                },
                {
                    field: "cOdometerKm",
                    title: "Odometer & Fuel",
                    width: 155,
                    media: "(min-width: 768px)",
                    template: '<div>#: kendo.toString(cOdometerKm, "n0") # km</div><div class="small text-muted-ink">Fuel: #: cFuelPercent #%</div>'
                },
                {
                    field: "cEstimatedRepairTotal",
                    title: "Est. Repair",
                    width: 125,
                    media: "(min-width: 992px)",
                    template: function (d) {
                        return '<span class="fw-bold">' + kendo.htmlEncode(RideNowCommon.formatInr(d.cEstimatedRepairTotal || 0)) + "</span>";
                    }
                },
                {
                    field: "cCreatedAt",
                    title: "Recorded",
                    width: 150,
                    media: "(min-width: 1024px)",
                    template: function (d) {
                        return kendo.htmlEncode(RideNowCommon.formatDateTimeDisplay(d.cCreatedAt));
                    }
                },
                {
                    title: "Accountability",
                    width: 125,
                    template: '<button type="button" class="btn-rn-outline px-2 py-1 small btn-compare-insp" data-bid="#: cBookingId #"><i class="bi bi-columns-gap" aria-hidden="true"></i> Compare</button>'
                }
            ]
        }).data("kendoGrid");
    }

    function openNewInspectionModal() {
        $("#lblInspModalAlert").addClass("d-none").text("");
        $("#frmInspection")[0].reset();
        $("#txtInspOdometer").val("18500");
        $("#txtInspFuel").val("85");
        $("#lblInspFuelVal").text("85%");
        $("#txtInspectionPhotos").val("");
        pendingDamages = [];
        renderPendingDamages();

        if (typeCombo) {
            typeCombo.value("CheckOut");
        }
        if (bookingCombo && bookingsCache.length > 0) {
            bookingCombo.value(String(bookingsCache[0].cBookingId));
        }

        inspWindow.center().open();
    }

    function addDamageRow() {
        var partVal = partCombo ? partCombo.value() : "Front Bumper";
        var sevVal = severityCombo ? severityCombo.value() : "Minor";
        var noteVal = $.trim($("#txtDamageNotes").val()) || "Visible exterior mark";
        var costVal = parseFloat($("#txtRepairCost").val());
        if (isNaN(costVal) || costVal < 0) {
            costVal = 0;
        }

        pendingDamages.push({
            part: partVal,
            severity: sevVal,
            description: noteVal,
            estimatedRepairCost: costVal
        });

        $("#txtDamageNotes").val("");
        renderPendingDamages();
    }

    function renderPendingDamages() {
        var host = $("#lstPendingDamages").empty();
        var sum = 0;

        for (var i = 0; i < pendingDamages.length; i++) {
            var item = pendingDamages[i];
            sum += Number(item.estimatedRepairCost || 0);

            var row = $('<div class="p-2 rounded border d-flex flex-wrap justify-content-between align-items-center gap-2 small"></div>');
            var infoWrap = $('<div class="d-flex flex-wrap align-items-center gap-2"></div>');
            var sevCls = item.severity === "Critical" ? "rn-badge-danger" : (item.severity === "Major" ? "rn-badge-warning" : "rn-badge-primary");
            infoWrap.append($('<span class="rn-badge ' + sevCls + '"></span>').text(item.severity));
            infoWrap.append($("<strong></strong>").text(item.part));
            infoWrap.append($('<span class="text-muted-ink"></span>').text(item.description));

            var rightWrap = $('<div class="d-flex align-items-center gap-2"></div>');
            rightWrap.append($("<strong></strong>").text(RideNowCommon.formatInr(item.estimatedRepairCost)));
            var btnRem = $('<button type="button" class="btn-rn-outline px-2 py-0 small btn-remove-damage"></button>')
                .attr("data-idx", String(i))
                .text("Remove");
            rightWrap.append(btnRem);

            row.append(infoWrap).append(rightWrap);
            host.append(row);
        }

        if (pendingDamages.length === 0) {
            host.append($('<div class="small text-muted-ink"></div>').text("No damage items added (clean vehicle condition)."));
        }

        $("#lblTotalRepairEst").text(RideNowCommon.formatInr(sum));
    }

    function saveInspection() {
        $("#lblInspModalAlert").addClass("d-none").text("");

        var bookingId = bookingCombo && bookingCombo.value() ? parseInt(bookingCombo.value(), 10) : 0;
        if (!bookingId) {
            $("#lblInspModalAlert").text(RideNowMessages.validationSummaryError).removeClass("d-none");
            return;
        }

        var vehicleId = 1;
        for (var i = 0; i < bookingsCache.length; i++) {
            if (bookingsCache[i].cBookingId === bookingId) {
                vehicleId = bookingsCache[i].cVehicleId;
                break;
            }
        }

        var repairSum = 0;
        for (var d = 0; d < pendingDamages.length; d++) {
            repairSum += Number(pendingDamages[d].estimatedRepairCost || 0);
        }

        var formData = new FormData();
        formData.append("CBookingId", String(bookingId));
        formData.append("CVehicleId", String(vehicleId));
        formData.append("CInspectionType", typeCombo ? typeCombo.value() : "CheckOut");
        formData.append("COdometerKm", String(parseInt($("#txtInspOdometer").val(), 10) || 0));
        formData.append("CFuelPercent", String(parseInt($("#txtInspFuel").val(), 10) || 0));
        formData.append("CDamageList", JSON.stringify(pendingDamages));
        formData.append("CEstimatedRepairTotal", String(repairSum));
        formData.append("CNotes", $.trim($("#txtInspNotes").val()));

        var photoInput = document.getElementById("txtInspectionPhotos");
        if (photoInput && photoInput.files && photoInput.files.length > 0) {
            for (var p = 0; p < photoInput.files.length; p++) {
                formData.append("UploadedPhotos", photoInput.files[p]);
            }
        }

        $("#btnSaveInspection").prop("disabled", true);
        $("#lblBtnSaveInspection").text("Saving...");

        ApiClient.postFormData("/api/inspection", formData).done(function (res) {
            $("#btnSaveInspection").prop("disabled", false);
            $("#lblBtnSaveInspection").text("Save inspection report");

            if (res && res.success) {
                inspWindow.close();
                if (inspGrid) {
                    inspGrid.dataSource.read();
                }

                if (res.data && res.data.autoScheduledMaintenanceJobId) {
                    RideNowCommon.showToast("Inspection saved & repair maintenance job #" + res.data.autoScheduledMaintenanceJobId + " auto-scheduled (vehicle blocked).", "warning");
                } else {
                    RideNowCommon.showToast(res.message || RideNowMessages.inspectionSavedSuccess, "success");
                }
            }
        }).fail(function (jqxhr) {
            $("#btnSaveInspection").prop("disabled", false);
            $("#lblBtnSaveInspection").text("Save inspection report");
            $("#lblInspModalAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function openCompareModal(bookingid) {
        $("#pnlCompareCheckOut").empty().append($('<p class="text-muted-ink mb-0"></p>').text("Loading Check-Out record..."));
        $("#pnlCompareCheckIn").empty().append($('<p class="text-muted-ink mb-0"></p>').text("Loading Check-In record..."));
        compareWindow.center().open();

        ApiClient.get("/api/inspection/booking/" + bookingid).done(function (res) {
            var records = (res && res.success && Array.isArray(res.data)) ? res.data : [];
            var checkOutRec = null;
            var checkInRec = null;

            for (var i = 0; i < records.length; i++) {
                if (records[i].cInspectionType === "CheckOut") {
                    checkOutRec = records[i];
                } else if (records[i].cInspectionType === "CheckIn") {
                    checkInRec = records[i];
                }
            }

            renderCompareColumn("#pnlCompareCheckOut", checkOutRec, "No Check-Out inspection recorded for this booking.");
            renderCompareColumn("#pnlCompareCheckIn", checkInRec, "No Check-In return inspection recorded yet.");
        });
    }

    function renderCompareColumn(panelselector, record, emptytext) {
        var host = $(panelselector).empty();
        if (!record) {
            host.append($('<p class="text-muted-ink mb-0"></p>').text(emptytext));
            return;
        }

        host.append($('<div class="fw-bold mb-1"></div>').text((record.vehicleTitle || "") + " (" + (record.registrationNumber || "") + ")"));
        host.append($('<div class="text-muted-ink mb-2"></div>').text("Inspector: " + (record.inspectorName || "Admin") + " • " + RideNowCommon.formatDateTimeDisplay(record.cCreatedAt)));
        host.append($("<div></div>").text("Odometer: " + Number(record.cOdometerKm || 0).toLocaleString("en-IN") + " km"));
        host.append($("<div></div>").text("Fuel / Battery: " + (record.cFuelPercent || 0) + "%"));
        host.append($('<div class="mb-2"></div>').text("Estimated Repair: " + RideNowCommon.formatInr(record.cEstimatedRepairTotal || 0)));

        if (record.cNotes) {
            host.append($('<p class="text-muted-ink mb-2"></p>').text("Notes: " + record.cNotes));
        }

        var damages = [];
        try {
            damages = record.cDamageList ? JSON.parse(record.cDamageList) : [];
        } catch (err) {
            damages = [];
        }

        var dmgWrap = $('<div class="d-grid gap-1 mb-2"></div>');
        if (damages.length === 0) {
            dmgWrap.append($('<span class="rn-badge rn-badge-success align-self-start"></span>').text("Zero Damages Logged"));
        } else {
            for (var i = 0; i < damages.length; i++) {
                var dm = damages[i];
                dmgWrap.append($('<div class="p-1 rounded border"></div>').text("[" + (dm.severity || "Minor") + "] " + (dm.part || "") + ": " + (dm.description || "") + " (" + RideNowCommon.formatInr(dm.estimatedRepairCost || 0) + ")"));
            }
        }
        host.append(dmgWrap);

        var photos = [];
        try {
            photos = record.cPhotoFiles ? JSON.parse(record.cPhotoFiles) : [];
        } catch (err) {
            photos = [];
        }

        if (photos.length > 0) {
            var photoGrid = $('<div class="d-flex flex-wrap gap-2 mt-2"></div>');
            for (var p = 0; p < photos.length; p++) {
                var fullUrl = photos[p].indexOf("http") === 0 ? photos[p] : ApiClient.buildUrl(photos[p]);
                var imgEl = $('<img class="rounded border" width="90" height="62" loading="lazy" />')
                    .attr("src", fullUrl)
                    .attr("alt", "Inspection evidence photo " + (p + 1));
                photoGrid.append(imgEl);
            }
            host.append(photoGrid);
        }
    }

    function bindEvents() {
        $("#btnOpenNewInspection").on("click", function () {
            openNewInspectionModal();
        });

        $("#btnCancelInspection").on("click", function () {
            inspWindow.close();
        });

        $("#btnCloseCompareModal").on("click", function () {
            compareWindow.close();
        });

        $("#txtInspFuel").on("input change", function () {
            $("#lblInspFuelVal").text($(this).val() + "%");
        });

        $("#btnAddDamageRow").on("click", function () {
            addDamageRow();
        });

        $("#lstPendingDamages").on("click", ".btn-remove-damage", function () {
            var idx = parseInt($(this).attr("data-idx"), 10);
            if (!isNaN(idx) && idx >= 0 && idx < pendingDamages.length) {
                pendingDamages.splice(idx, 1);
                renderPendingDamages();
            }
        });

        $("#btnSaveInspection").on("click", function () {
            saveInspection();
        });

        $("#btnApplyInspectionFilter, #btnRefreshInspections").on("click", function () {
            if (inspGrid) {
                inspGrid.dataSource.page(1);
            }
        });

        $("#dgridInspections").on("click", ".btn-compare-insp", function () {
            var bid = parseInt($(this).attr("data-bid"), 10);
            if (bid) {
                openCompareModal(bid);
            }
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        openCompareModal: openCompareModal
    };
})();