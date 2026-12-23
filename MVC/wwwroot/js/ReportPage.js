var ReportPage = (function () {
    var startDatePicker = null;
    var endDatePicker = null;
    var csvTypeCombo = null;
    var revenueGrid = null;
    var utilizationGrid = null;
    var costGrid = null;

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        var defaultStart = new Date(2024, 10, 1);
        var defaultEnd = new Date();

        if ($.fn.kendoDatePicker) {
            startDatePicker = $("#txtReportStartDate").kendoDatePicker({
                format: "yyyy-MM-dd",
                value: defaultStart
            }).data("kendoDatePicker");

            endDatePicker = $("#txtReportEndDate").kendoDatePicker({
                format: "yyyy-MM-dd",
                value: defaultEnd
            }).data("kendoDatePicker");
        }

        csvTypeCombo = $("#cmbCsvReportType").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Revenue Rollup", value: "revenue" },
                { text: "Utilization Cube", value: "utilization" },
                { text: "Operating Cost", value: "cost" }
            ],
            value: "revenue"
        }).data("kendoDropDownList");

        initRevenueGrid();
        initUtilizationGrid();
        initOperatingCostGrid();
    }

    function getDateQueryParams() {
        var sDate = startDatePicker && startDatePicker.value() ? kendo.toString(startDatePicker.value(), "yyyy-MM-dd") : "2024-11-01";
        var eDate = endDatePicker && endDatePicker.value() ? kendo.toString(endDatePicker.value(), "yyyy-MM-dd") : kendo.toString(new Date(), "yyyy-MM-dd");
        return {
            startDate: sDate,
            endDate: eDate
        };
    }

    function initRevenueGrid() {
        revenueGrid = $("#dgridRevenueReport").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var q = getDateQueryParams();
                        ApiClient.get("/api/report/revenue", q).done(function (res) {
                            if (res && res.success && Array.isArray(res.data)) {
                                options.success(res.data);
                            } else {
                                options.success([]);
                            }
                        }).fail(function (jqxhr) {
                            $("#lblReportAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
                            options.success([]);
                        });
                    }
                },
                pageSize: 12
            },
            pageable: {
                pageSizes: [12, 25, 50],
                buttonCount: 5
            },
            scrollable: false,
            columns: [
                {
                    field: "categoryName",
                    title: "Category",
                    template: function (d) {
                        var safe = kendo.htmlEncode(d.categoryName || "");
                        return d.isSubtotal ? '<span class="rn-badge rn-badge-accent">' + safe + "</span>" : '<span class="fw-semibold">' + safe + "</span>";
                    }
                },
                {
                    field: "revenueMonth",
                    title: "Month / Level",
                    width: 155,
                    template: function (d) {
                        var safe = kendo.htmlEncode(d.revenueMonth || "");
                        return d.isSubtotal ? '<strong class="small">' + safe + "</strong>" : safe;
                    }
                },
                {
                    field: "bookingCount",
                    title: "Bookings",
                    width: 105,
                    template: "#: kendo.toString(bookingCount, 'n0') #"
                },
                {
                    field: "grossRental",
                    title: "Gross Rental",
                    media: "(min-width: 992px)",
                    template: function (d) { return kendo.htmlEncode(RideNowCommon.formatInr(d.grossRental)); }
                },
                {
                    field: "totalGst",
                    title: "18% GST",
                    media: "(min-width: 768px)",
                    template: function (d) { return kendo.htmlEncode(RideNowCommon.formatInr(d.totalGst)); }
                },
                {
                    field: "netRevenue",
                    title: "Net Revenue (INR)",
                    template: function (d) {
                        return '<span class="fw-bold">' + kendo.htmlEncode(RideNowCommon.formatInr(d.netRevenue)) + "</span>";
                    }
                }
            ]
        }).data("kendoGrid");
    }

    function initUtilizationGrid() {
        utilizationGrid = $("#dgridUtilizationReport").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        ApiClient.get("/api/report/utilization").done(function (res) {
                            if (res && res.success && Array.isArray(res.data)) {
                                options.success(res.data);
                            } else {
                                options.success([]);
                            }
                        }).fail(function () {
                            options.success([]);
                        });
                    }
                },
                pageSize: 10
            },
            pageable: {
                pageSizes: [10, 20, 40],
                buttonCount: 5
            },
            scrollable: false,
            columns: [
                {
                    field: "city",
                    title: "Gujarat City",
                    template: function (d) {
                        var safe = kendo.htmlEncode(d.city || "");
                        return d.isSubtotal ? '<span class="rn-badge rn-badge-primary">' + safe + "</span>" : '<span class="fw-semibold">' + safe + "</span>";
                    }
                },
                {
                    field: "categoryName",
                    title: "Category",
                    template: function (d) {
                        var safe = kendo.htmlEncode(d.categoryName || "");
                        return d.isSubtotal ? "<strong>" + safe + "</strong>" : safe;
                    }
                },
                {
                    field: "vehicleCount",
                    title: "Vehicles",
                    width: 95,
                    media: "(min-width: 768px)",
                    template: "#: vehicleCount #"
                },
                {
                    field: "bookingCount",
                    title: "Bookings",
                    width: 105,
                    template: "#: kendo.toString(bookingCount, 'n0') #"
                },
                {
                    field: "rentedHours",
                    title: "Rented Hours",
                    width: 130,
                    media: "(min-width: 992px)",
                    template: "#: kendo.toString(rentedHours, 'n1') # hrs"
                },
                {
                    field: "netRevenue",
                    title: "Net Revenue (INR)",
                    template: function (d) {
                        return '<span class="fw-bold">' + kendo.htmlEncode(RideNowCommon.formatInr(d.netRevenue)) + "</span>";
                    }
                }
            ]
        }).data("kendoGrid");
    }

    function initOperatingCostGrid() {
        costGrid = $("#dgridOperatingCostReport").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var q = getDateQueryParams();
                        ApiClient.get("/api/report/operating-cost", q).done(function (res) {
                            if (res && res.success && Array.isArray(res.data)) {
                                options.success(res.data);
                            } else {
                                options.success([]);
                            }
                        }).fail(function () {
                            options.success([]);
                        });
                    }
                },
                pageSize: 10
            },
            pageable: true,
            scrollable: false,
            columns: [
                {
                    field: "categoryName",
                    title: "Category",
                    template: function (d) {
                        var safe = kendo.htmlEncode(d.categoryName || "");
                        return d.isSubtotal ? '<span class="rn-badge rn-badge-warning">' + safe + "</span>" : '<span class="fw-semibold">' + safe + "</span>";
                    }
                },
                {
                    field: "jobType",
                    title: "Service Job Type",
                    template: "#: jobType #"
                },
                {
                    field: "jobCount",
                    title: "Jobs",
                    width: 90,
                    template: "#: jobCount #"
                },
                {
                    field: "avgJobCost",
                    title: "Avg Cost",
                    media: "(min-width: 768px)",
                    template: function (d) { return kendo.htmlEncode(RideNowCommon.formatInr(d.avgJobCost)); }
                },
                {
                    field: "totalCost",
                    title: "Total Maintenance Cost",
                    template: function (d) {
                        return '<span class="fw-bold">' + kendo.htmlEncode(RideNowCommon.formatInr(d.totalCost)) + "</span>";
                    }
                }
            ]
        }).data("kendoGrid");
    }

    function exportSafeCsv() {
        $("#lblReportAlert").addClass("d-none").text("");
        var reportType = csvTypeCombo ? csvTypeCombo.value() : "revenue";
        var q = getDateQueryParams();
        var url = ApiClient.buildUrl("/api/report/export-csv")
            + "?reportType=" + encodeURIComponent(reportType)
            + "&startDate=" + encodeURIComponent(q.startDate)
            + "&endDate=" + encodeURIComponent(q.endDate);

        var token = null;
        try {
            token = sessionStorage.getItem("rn_access_token");
        } catch (err) {
        }

        $("#btnExportCsv").prop("disabled", true);
        $("#lblBtnExportCsv").text("Exporting...");

        window.fetch(url, {
            method: "GET",
            headers: token ? { "Authorization": "Bearer " + token } : {}
        }).then(function (resp) {
            if (!resp.ok) {
                throw new Error("CSV export rejected with status " + resp.status);
            }
            return resp.blob();
        }).then(function (blob) {
            var blobUrl = window.URL.createObjectURL(blob);
            var tempLink = document.createElement("a");
            tempLink.href = blobUrl;
            tempLink.download = "ridenow_" + reportType + "_report.csv";
            document.body.appendChild(tempLink);
            tempLink.click();
            document.body.removeChild(tempLink);
            window.URL.revokeObjectURL(blobUrl);
            RideNowCommon.showToast("Report CSV downloaded successfully.", "success");
        }).catch(function () {
            $("#lblReportAlert").text(RideNowMessages.unexpectedServerCondition).removeClass("d-none");
        }).finally(function () {
            $("#btnExportCsv").prop("disabled", false);
            $("#lblBtnExportCsv").text("Export CSV");
        });
    }

    function bindEvents() {
        $("#btnRunReports").on("click", function () {
            $("#lblReportAlert").addClass("d-none").text("");
            if (revenueGrid) {
                revenueGrid.dataSource.read();
            }
            if (costGrid) {
                costGrid.dataSource.read();
            }
        });

        $("#btnExportCsv").on("click", function () {
            exportSafeCsv();
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        exportSafeCsv: exportSafeCsv
    };
})();