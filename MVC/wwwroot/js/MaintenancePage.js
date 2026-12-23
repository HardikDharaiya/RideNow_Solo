var MaintenancePage = (function () {
    var dueGrid = null;
    var jobsGrid = null;
    var plansGrid = null;
    var scheduleWindow = null;
    var completeWindow = null;
    var jobStatusFilterCombo = null;
    var jobVehicleCombo = null;
    var jobPlanCombo = null;
    var jobTypeCombo = null;
    var jobDatePicker = null;
    var allVehicles = [];
    var allPlans = [];

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        jobStatusFilterCombo = $("#cmbJobStatusFilter").kendoDropDownList({
            optionLabel: "All job statuses",
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Scheduled", value: "Scheduled" },
                { text: "InProgress", value: "InProgress" },
                { text: "Completed", value: "Completed" },
                { text: "Cancelled", value: "Cancelled" }
            ],
            change: function () {
                if (jobsGrid) {
                    jobsGrid.dataSource.page(1);
                }
            }
        }).data("kendoDropDownList");

        jobVehicleCombo = $("#cmbJobVehicle").kendoDropDownList({
            optionLabel: "Select fleet vehicle",
            dataTextField: "displayLabel",
            dataValueField: "vehicleIdStr",
            filter: "contains",
            dataSource: [],
            change: function () {
                onVehicleDropdownChanged();
            }
        }).data("kendoDropDownList");

        jobPlanCombo = $("#cmbJobPlan").kendoDropDownList({
            optionLabel: "Custom / No specific plan",
            dataTextField: "cPlanName",
            dataValueField: "planIdStr",
            dataSource: [],
            change: function () {
                var selectedPlanId = jobPlanCombo ? jobPlanCombo.value() : "";
                for (var i = 0; i < allPlans.length; i++) {
                    if (allPlans[i].planIdStr === selectedPlanId) {
                        $("#txtJobDescription").val(allPlans[i].cPlanName + " periodic checklist service and multi-point inspection.");
                        break;
                    }
                }
            }
        }).data("kendoDropDownList");

        jobTypeCombo = $("#cmbJobType").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Preventative", value: "Preventative" },
                { text: "InspectionRepair", value: "InspectionRepair" },
                { text: "Emergency", value: "Emergency" }
            ],
            value: "Preventative"
        }).data("kendoDropDownList");

        if ($.fn.kendoDatePicker) {
            jobDatePicker = $("#txtJobScheduledDate").kendoDatePicker({
                format: "yyyy-MM-dd",
                value: new Date()
            }).data("kendoDatePicker");
        }

        scheduleWindow = $("#wndScheduleJob").removeClass("d-none").kendoWindow({
            title: "Schedule Preventative Workshop Service",
            modal: true,
            visible: false,
            resizable: false,
            width: "620px",
            actions: ["Close"]
        }).data("kendoWindow");

        completeWindow = $("#wndCompleteJob").removeClass("d-none").kendoWindow({
            title: "Complete Workshop Service & Restore Vehicle",
            modal: true,
            visible: false,
            resizable: false,
            width: "460px",
            actions: ["Close"]
        }).data("kendoWindow");

        loadLookupData();
        initDueGrid();
        initJobsGrid();
        initPlansGrid();
    }

    function loadLookupData() {
        ApiClient.get("/api/vehicle", { page: 1, pageSize: 100 }).done(function (res) {
            if (res && res.success && res.data && Array.isArray(res.data.data) && jobVehicleCombo) {
                allVehicles = [];
                for (var i = 0; i < res.data.data.length; i++) {
                    var v = res.data.data[i];
                    allVehicles.push({
                        cVehicleId: v.cVehicleId,
                        vehicleIdStr: String(v.cVehicleId),
                        cCategoryId: v.cCategoryId,
                        city: v.city || "Surat",
                        cRegistrationNumber: v.cRegistrationNumber,
                        cBrand: v.cBrand,
                        cModelName: v.cModelName,
                        cMileageKm: v.cMileageKm,
                        displayLabel: v.cRegistrationNumber + " \u2014 " + v.cBrand + " " + v.cModelName + " (" + Number(v.cMileageKm || 0).toLocaleString("en-IN") + " km)"
                    });
                }
                jobVehicleCombo.dataSource.data(allVehicles);
            }
        });

        ApiClient.get("/api/maintenance/plans").done(function (res) {
            if (res && res.success && Array.isArray(res.data)) {
                allPlans = [];
                for (var i = 0; i < res.data.length; i++) {
                    var p = res.data[i];
                    p.planIdStr = String(p.cMaintenancePlanId);
                    allPlans.push(p);
                }
                $("#lblKpiPlanCount").text(String(allPlans.length));
                if (jobPlanCombo) {
                    jobPlanCombo.dataSource.data(allPlans);
                }
            }
        });
    }

    function onVehicleDropdownChanged() {
        var selectedVid = jobVehicleCombo ? jobVehicleCombo.value() : "";
        if (!selectedVid) {
            return;
        }

        var matchedVehicle = null;
        for (var i = 0; i < allVehicles.length; i++) {
            if (allVehicles[i].vehicleIdStr === selectedVid) {
                matchedVehicle = allVehicles[i];
                break;
            }
        }

        if (!matchedVehicle) {
            return;
        }

        if (matchedVehicle.city) {
            $("#txtWorkshopName").val(matchedVehicle.city + " Authorized Fleet Service Bay");
        }

        if (matchedVehicle.cCategoryId && jobPlanCombo) {
            for (var p = 0; p < allPlans.length; p++) {
                if (allPlans[p].cCategoryId === matchedVehicle.cCategoryId) {
                    jobPlanCombo.value(allPlans[p].planIdStr);
                    $("#txtJobDescription").val(
                        allPlans[p].cPlanName +
                        " for " + matchedVehicle.cRegistrationNumber +
                        " (" + matchedVehicle.cBrand + " " + matchedVehicle.cModelName + ", odometer " +
                        Number(matchedVehicle.cMileageKm || 0).toLocaleString("en-IN") + " km)."
                    );
                    break;
                }
            }
        }
    }

    function initDueGrid() {
        dueGrid = $("#dgridMaintenanceDue").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        ApiClient.get("/api/maintenance/due").done(function (res) {
                            if (res && res.success && Array.isArray(res.data)) {
                                $("#lblKpiDueCount").text(String(res.data.length));
                                options.success(res.data);
                            } else {
                                options.success([]);
                            }
                        }).fail(function (jqxhr) {
                            options.error(jqxhr);
                        });
                    }
                }
            },
            scrollable: false,
            columns: [
                {
                    field: "cRegistrationNumber",
                    title: "Plate & Vehicle",
                    template: '<div class="fw-bold font-monospace">#: cRegistrationNumber #</div><div class="small text-muted-ink">#: cBrand # #: cModelName # (#: cCategoryName #)</div>'
                },
                {
                    field: "cCity",
                    title: "Gujarat Hub",
                    media: "(min-width: 768px)",
                    template: '<div class="fw-semibold">#: cCity #</div><div class="small text-muted-ink">#: cLocationName #</div>'
                },
                {
                    field: "cKmSinceLastService",
                    title: "Km Since Service",
                    width: 155,
                    template: '<div class="fw-bold">#: kendo.toString(cKmSinceLastService, "n0") # / #: kendo.toString(cIntervalKm, "n0") # km</div><div class="small text-muted-ink">Odometer: #: kendo.toString(cMileageKm, "n0") # km</div>'
                },
                {
                    field: "cDueReason",
                    title: "Alert Trigger",
                    width: 175,
                    media: "(min-width: 768px)",
                    template: function (d) {
                        var reason = d.cDueReason || "ApproachingService";
                        var badgeCls = reason === "ApproachingService" ? "rn-badge-warning" : "rn-badge-danger";
                        return '<span class="rn-badge ' + badgeCls + '">' + kendo.htmlEncode(reason) + "</span>";
                    }
                },
                {
                    field: "cStatus",
                    title: "Fleet Status",
                    width: 120,
                    template: '<span class="rn-spec-chip">#: cStatus #</span>'
                },
                {
                    title: "Action",
                    width: 145,
                    template: '<button type="button" class="btn-rn-accent px-2 py-1 small btn-quick-schedule" data-vid="#: cVehicleId #" data-pid="#: cMaintenancePlanId #"><i class="bi bi-wrench" aria-hidden="true"></i> Schedule</button>'
                }
            ]
        }).data("kendoGrid");
    }

    function initJobsGrid() {
        jobsGrid = $("#dgridMaintenanceJobs").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var q = {
                            page: options.data.page || 1,
                            pageSize: options.data.pageSize || 8,
                            status: jobStatusFilterCombo && jobStatusFilterCombo.value() ? jobStatusFilterCombo.value() : null
                        };
                        ApiClient.get("/api/maintenance/jobs", q).done(function (res) {
                            if (res && res.success && res.data) {
                                var list = Array.isArray(res.data.data) ? res.data.data : [];
                                var activeCnt = 0;
                                for (var i = 0; i < list.length; i++) {
                                    if (list[i].cStatus === "Scheduled" || list[i].cStatus === "InProgress") {
                                        activeCnt++;
                                    }
                                }
                                $("#lblKpiActiveJobs").text(String(activeCnt));
                                options.success(res.data);
                            } else {
                                options.error(res);
                            }
                        }).fail(function (jqxhr) {
                            options.error(jqxhr);
                        });
                    }
                },
                schema: {
                    data: "data",
                    total: "total",
                    model: { id: "cMaintenanceJobId" }
                },
                pageSize: 8,
                serverPaging: true
            },
            pageable: true,
            scrollable: false,
            columns: [
                {
                    field: "registrationNumber",
                    title: "Vehicle & Plate",
                    template: '<div class="fw-bold font-monospace">#: registrationNumber #</div><div class="small text-muted-ink">#: vehicleBrand # #: vehicleModelName #</div>'
                },
                {
                    field: "cDescription",
                    title: "Work Order & Workshop",
                    template: '<div class="fw-semibold">#: cDescription #</div><div class="small text-muted-ink">#: cWorkshopName # &bull; #: cJobType #</div>'
                },
                {
                    field: "cScheduledDate",
                    title: "Scheduled Date",
                    width: 130,
                    media: "(min-width: 768px)",
                    template: function (d) {
                        return kendo.htmlEncode(String(d.cScheduledDate || "").substring(0, 10));
                    }
                },
                {
                    field: "cActualCost",
                    title: "Cost (INR)",
                    width: 120,
                    media: "(min-width: 992px)",
                    template: function (d) {
                        return '<span class="fw-bold">' + kendo.htmlEncode(RideNowCommon.formatInr(d.cActualCost)) + "</span>";
                    }
                },
                {
                    field: "cStatus",
                    title: "Status",
                    width: 115,
                    template: function (d) {
                        var st = d.cStatus || "Scheduled";
                        var cls = st === "Completed" ? "rn-badge-success" : "rn-badge-warning";
                        return '<span class="rn-badge ' + cls + '">' + kendo.htmlEncode(st) + "</span>";
                    }
                },
                {
                    title: "Action",
                    width: 135,
                    template: function (d) {
                        if (d.cStatus === "Scheduled" || d.cStatus === "InProgress") {
                            var label = kendo.htmlEncode((d.registrationNumber || "") + " (" + (d.vehicleModelName || "") + ")");
                            return '<button type="button" class="btn-rn-primary px-2 py-1 small btn-open-complete" data-id="' + d.cMaintenanceJobId + '" data-odo="' + (d.cOdometerAtService || 15000) + '" data-veh="' + label + '"><i class="bi bi-check2" aria-hidden="true"></i> Complete</button>';
                        }
                        return '<span class="small text-muted-ink">Closed</span>';
                    }
                }
            ]
        }).data("kendoGrid");
    }

    function initPlansGrid() {
        plansGrid = $("#dgridMaintenancePlans").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        ApiClient.get("/api/maintenance/plans").done(function (res) {
                            if (res && res.success && Array.isArray(res.data)) {
                                options.success(res.data);
                            } else {
                                options.success([]);
                            }
                        }).fail(function (jqxhr) {
                            options.error(jqxhr);
                        });
                    }
                }
            },
            scrollable: false,
            columns: [
                {
                    field: "categoryName",
                    title: "Category",
                    width: 130,
                    template: '<span class="fw-bold">#: categoryName #</span>'
                },
                {
                    field: "cPlanName",
                    title: "Preventative Plan Name",
                    template: '<span class="fw-semibold">#: cPlanName #</span>'
                },
                {
                    field: "cIntervalKm",
                    title: "Service Intervals",
                    width: 210,
                    template: "Every #: kendo.toString(cIntervalKm, 'n0') # km or #: cIntervalDays # days"
                },
                {
                    field: "cEstimatedCost",
                    title: "Estimated Cost",
                    width: 140,
                    media: "(min-width: 768px)",
                    template: function (d) {
                        return kendo.htmlEncode(RideNowCommon.formatInr(d.cEstimatedCost));
                    }
                }
            ]
        }).data("kendoGrid");
    }

    function ensureVehicleInCombo(presetdata) {
        if (!presetdata || !presetdata.cVehicleId || !jobVehicleCombo) {
            return;
        }

        var vidStr = String(presetdata.cVehicleId);
        var exists = false;
        for (var i = 0; i < allVehicles.length; i++) {
            if (allVehicles[i].vehicleIdStr === vidStr) {
                exists = true;
                break;
            }
        }

        if (!exists) {
            var newItem = {
                cVehicleId: presetdata.cVehicleId,
                vehicleIdStr: vidStr,
                cCategoryId: presetdata.cCategoryId || 0,
                city: presetdata.cCity || "Surat",
                cRegistrationNumber: presetdata.cRegistrationNumber || ("Vehicle #" + vidStr),
                cBrand: presetdata.cBrand || "",
                cModelName: presetdata.cModelName || "",
                cMileageKm: presetdata.cMileageKm || 0,
                displayLabel: (presetdata.cRegistrationNumber || "") + " \u2014 " + (presetdata.cBrand || "") + " " + (presetdata.cModelName || "") + " (" + Number(presetdata.cMileageKm || 0).toLocaleString("en-IN") + " km)"
            };
            allVehicles.unshift(newItem);
            jobVehicleCombo.dataSource.data(allVehicles);
        }
    }

    function ensurePlanInCombo(presetdata) {
        if (!presetdata || !presetdata.cMaintenancePlanId || !jobPlanCombo) {
            return;
        }

        var pidStr = String(presetdata.cMaintenancePlanId);
        var exists = false;
        for (var i = 0; i < allPlans.length; i++) {
            if (allPlans[i].planIdStr === pidStr) {
                exists = true;
                break;
            }
        }

        if (!exists && presetdata.cPlanName) {
            var newPlan = {
                cMaintenancePlanId: presetdata.cMaintenancePlanId,
                planIdStr: pidStr,
                cCategoryId: presetdata.cCategoryId || 0,
                cPlanName: presetdata.cPlanName
            };
            allPlans.push(newPlan);
            jobPlanCombo.dataSource.data(allPlans);
        }
    }

    function openScheduleModal(presetdata) {
        $("#lblScheduleJobAlert").addClass("d-none").text("");

        var hasPreset = presetdata && presetdata.cVehicleId;
        if (hasPreset) {
            ensureVehicleInCombo(presetdata);
            ensurePlanInCombo(presetdata);
        }

        if (jobVehicleCombo) {
            jobVehicleCombo.value(hasPreset ? String(presetdata.cVehicleId) : "");
        }

        if (jobPlanCombo) {
            if (hasPreset && presetdata.cMaintenancePlanId) {
                jobPlanCombo.value(String(presetdata.cMaintenancePlanId));
            } else {
                jobPlanCombo.value("");
            }
        }

        if (jobTypeCombo) {
            jobTypeCombo.value("Preventative");
        }

        if (jobDatePicker) {
            jobDatePicker.value(new Date());
        }

        if (hasPreset) {
            var cityVal = presetdata.cCity || "Surat";
            $("#txtWorkshopName").val(cityVal + " Authorized Fleet Service Bay");

            var planTitle = presetdata.cPlanName || "Periodic Preventative Maintenance";
            var plateTitle = presetdata.cRegistrationNumber || "";
            var reasonText = presetdata.cDueReason ? (" [" + presetdata.cDueReason + "]") : "";
            var kmText = presetdata.cKmSinceLastService !== undefined
                ? (" (" + Number(presetdata.cKmSinceLastService).toLocaleString("en-IN") + " km since last service, odometer " + Number(presetdata.cMileageKm || 0).toLocaleString("en-IN") + " km)")
                : "";

            $("#txtJobDescription").val(planTitle + " for " + plateTitle + reasonText + kmText + ".");
        } else {
            $("#txtWorkshopName").val("Surat Vesu Authorized Service Bay");
            $("#txtJobDescription").val("10,000 km synthetic oil, filter, and brake inspection");
        }

        scheduleWindow.center().open();
    }

    function submitScheduleJob() {
        $("#lblScheduleJobAlert").addClass("d-none").text("");
        var vehicleId = jobVehicleCombo && jobVehicleCombo.value() ? parseInt(jobVehicleCombo.value(), 10) : 0;
        var planId = jobPlanCombo && jobPlanCombo.value() ? parseInt(jobPlanCombo.value(), 10) : null;
        var workshop = $.trim($("#txtWorkshopName").val());
        var desc = $.trim($("#txtJobDescription").val());
        var schedDate = jobDatePicker && jobDatePicker.value() ? kendo.toString(jobDatePicker.value(), "yyyy-MM-dd") : kendo.toString(new Date(), "yyyy-MM-dd");

        if (!vehicleId || workshop.length < 3 || desc.length < 5) {
            $("#lblScheduleJobAlert").text(RideNowMessages.validationSummaryError).removeClass("d-none");
            return;
        }

        ApiClient.post("/api/maintenance/jobs", {
            cVehicleId: vehicleId,
            cMaintenancePlanId: planId,
            cJobType: jobTypeCombo ? jobTypeCombo.value() : "Preventative",
            cDescription: desc,
            cScheduledDate: schedDate,
            cWorkshopName: workshop
        }).done(function (res) {
            if (res && res.success) {
                scheduleWindow.close();
                RideNowCommon.showToast(res.message || RideNowMessages.maintenanceScheduledSuccess, "success");
                refreshAllGrids();
            }
        }).fail(function (jqxhr) {
            $("#lblScheduleJobAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function openCompleteModal(jobid, odometer, vehiclelabel) {
        $("#lblCompleteJobAlert").addClass("d-none").text("");
        $("#txtCompleteJobId").val(String(jobid));
        $("#txtCompleteVehicleReadonly").val(vehiclelabel || "Fleet Vehicle");
        $("#txtCompleteOdometer").val(odometer || 15000);
        $("#txtCompleteActualCost").val("5800");
        completeWindow.center().open();
    }

    function submitCompleteJob() {
        $("#lblCompleteJobAlert").addClass("d-none").text("");
        var jobId = parseInt($("#txtCompleteJobId").val(), 10) || 0;
        var odo = parseInt($("#txtCompleteOdometer").val(), 10) || 0;
        var cost = parseFloat($("#txtCompleteActualCost").val()) || 0;

        if (!jobId || odo < 0 || cost < 0) {
            $("#lblCompleteJobAlert").text(RideNowMessages.validationSummaryError).removeClass("d-none");
            return;
        }

        ApiClient.put("/api/maintenance/jobs/" + jobId + "/complete", {
            actualCost: cost,
            odometerAtService: odo
        }).done(function (res) {
            if (res && res.success) {
                completeWindow.close();
                RideNowCommon.showToast(res.message || RideNowMessages.maintenanceCompletedSuccess, "success");
                refreshAllGrids();
            }
        }).fail(function (jqxhr) {
            $("#lblCompleteJobAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function refreshAllGrids() {
        if (dueGrid) {
            dueGrid.dataSource.read();
        }
        if (jobsGrid) {
            jobsGrid.dataSource.read();
        }
        if (plansGrid) {
            plansGrid.dataSource.read();
        }
    }

    function bindEvents() {
        $("#btnRefreshMaintenance").on("click", function () {
            refreshAllGrids();
        });

        $("#btnOpenScheduleJob").on("click", function () {
            openScheduleModal(null);
        });

        $("#dgridMaintenanceDue").on("click", ".btn-quick-schedule", function () {
            var tr = $(this).closest("tr");
            var rowData = dueGrid ? dueGrid.dataItem(tr) : null;
            if (rowData && rowData.cVehicleId) {
                openScheduleModal(rowData);
            } else {
                var vid = parseInt($(this).attr("data-vid"), 10) || 0;
                var pid = parseInt($(this).attr("data-pid"), 10) || 0;
                openScheduleModal({
                    cVehicleId: vid,
                    cMaintenancePlanId: pid
                });
            }
        });

        $("#dgridMaintenanceJobs").on("click", ".btn-open-complete", function () {
            var jid = parseInt($(this).attr("data-id"), 10) || 0;
            var odo = parseInt($(this).attr("data-odo"), 10) || 15000;
            var veh = $(this).attr("data-veh") || "";
            openCompleteModal(jid, odo, veh);
        });

        $("#btnCancelScheduleModal").on("click", function () { scheduleWindow.close(); });
        $("#btnConfirmScheduleJob").on("click", function () { submitScheduleJob(); });

        $("#btnCancelCompleteModal").on("click", function () { completeWindow.close(); });
        $("#btnConfirmCompleteJob").on("click", function () { submitCompleteJob(); });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        refreshAllGrids: refreshAllGrids,
        openScheduleModal: openScheduleModal
    };
})();