var DashboardPage = (function () {
    var revenueChart = null;
    var categoryChart = null;
    var auditGrid = null;
    var auditEntityCombo = null;
    var lastSummaryData = null;

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        auditEntityCombo = $("#cmbAuditEntityFilter").kendoDropDownList({
            optionLabel: "All audited modules",
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Authentication & Users (t_user)", value: "t_user" },
                { text: "Vehicle Status Triggers (t_vehicle)", value: "t_vehicle" },
                { text: "AI Insights (t_aiinsight)", value: "t_aiinsight" },
                { text: "Bookings Controller", value: "Booking" },
                { text: "Pricing Controller", value: "Pricing" },
                { text: "Maintenance Controller", value: "Maintenance" }
            ],
            change: function () {
                if (auditGrid) {
                    auditGrid.dataSource.page(1);
                }
            }
        }).data("kendoDropDownList");

        initAuditGrid();
        loadDashboardSummary();

        $(document).on("ridenow:themechanged", function () {
            if (lastSummaryData) {
                renderRevenueTrendChart(lastSummaryData.monthlyTrend || []);
                renderCategoryChart(lastSummaryData.categoryBreakdown || []);
            }
        });

        $(window).on("resize", function () {
            if (revenueChart) {
                revenueChart.resize();
            }
            if (categoryChart) {
                categoryChart.resize();
            }
        });
    }

    function loadDashboardSummary() {
        $("#lblDashboardAlert").addClass("d-none").text("");

        ApiClient.get("/api/dashboard/summary").done(function (res) {
            if (!res || !res.success || !res.data) {
                return;
            }
            lastSummaryData = res.data;
            renderKpis(res.data.kpis || {});
            renderRevenueTrendChart(res.data.monthlyTrend || []);
            renderCategoryChart(res.data.categoryBreakdown || []);
            renderTopVehicles(res.data.topBookedVehicles || []);
        }).fail(function (jqxhr) {
            $("#lblDashboardAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function renderKpis(kpis) {
        var totalRev = Number(kpis.totalRevenue || 0);
        var utilPct = Number(kpis.fleetUtilizationPercent || 0);
        var totalBookings = Number(kpis.totalBookings || 0);
        var maintDue = Number(kpis.maintenanceDueCount || 0);

        RideNowAnimations.animateCountUp("lblKpiTotalRevenue", Math.round(totalRev), { prefix: "INR " });
        RideNowAnimations.animateCountUp("lblKpiUtilizationPct", utilPct, { decimals: 1, suffix: "%" });
        RideNowAnimations.animateCountUp("lblKpiTotalBookings", totalBookings, {});
        RideNowAnimations.animateCountUp("lblKpiMaintDue", maintDue, {});

        $("#lblKpiOperatingCost").text("Maintenance Cost: " + RideNowCommon.formatInr(kpis.totalOperatingCost || 0));
        $("#lblKpiFleetRatio").text((kpis.availableVehicles || 0) + " / " + (kpis.totalVehicles || 40) + " Available");
        $("#lblKpiActiveBookings").text((kpis.activeBookings || 0) + " Active / Confirmed");
        $("#lblKpiAvgRating").text("Avg Rating: " + Number(kpis.avgCustomerRating || 5).toFixed(2) + " / 5");
    }

    function renderRevenueTrendChart(trendrows) {
        if (!window.Chart) {
            return;
        }

        var canvas = document.getElementById("cnvRevenueTrend");
        if (!canvas) {
            return;
        }

        var labels = [];
        var revValues = [];
        var costValues = [];

        for (var i = 0; i < trendrows.length; i++) {
            labels.push(trendrows[i].month || "");
            revValues.push(Number(trendrows[i].netRevenue || 0));
            costValues.push(Number(trendrows[i].operatingCost || 0));
        }

        var primaryColor = RideNowCommon.getCssVar("--color-primary") || "#B94A26";
        var secondaryColor = RideNowCommon.getCssVar("--color-secondary") || "#3E513C";
        var inkColor = RideNowCommon.getCssVar("--color-ink") || "#222018";
        var borderColor = RideNowCommon.getCssVar("--color-border") || "#D2C6B0";

        if (revenueChart) {
            revenueChart.destroy();
        }

        revenueChart = new Chart(canvas.getContext("2d"), {
            type: "bar",
            data: {
                labels: labels,
                datasets: [
                    {
                        type: "bar",
                        label: "Net Revenue (INR)",
                        data: revValues,
                        backgroundColor: primaryColor,
                        borderRadius: 6
                    },
                    {
                        type: "line",
                        label: "Operating / Maintenance Cost (INR)",
                        data: costValues,
                        borderColor: secondaryColor,
                        backgroundColor: secondaryColor,
                        tension: 0.25,
                        borderWidth: 2
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: { labels: { color: inkColor } }
                },
                scales: {
                    x: {
                        ticks: { color: inkColor },
                        grid: { color: borderColor }
                    },
                    y: {
                        beginAtZero: true,
                        ticks: { color: inkColor },
                        grid: { color: borderColor }
                    }
                }
            }
        });
    }

    function renderCategoryChart(catrows) {
        if (!window.Chart) {
            return;
        }

        var canvas = document.getElementById("cnvCategoryShare");
        if (!canvas) {
            return;
        }

        var labels = [];
        var revValues = [];

        for (var i = 0; i < catrows.length; i++) {
            labels.push(catrows[i].categoryName || "Category");
            revValues.push(Number(catrows[i].netRevenue || 0));
        }

        var palette = [
            RideNowCommon.getCssVar("--color-primary") || "#B94A26",
            RideNowCommon.getCssVar("--color-secondary") || "#3E513C",
            RideNowCommon.getCssVar("--color-accent") || "#D68C2A",
            RideNowCommon.getCssVar("--color-success") || "#3D6B4A",
            RideNowCommon.getCssVar("--color-warning") || "#D48A1E"
        ];
        var inkColor = RideNowCommon.getCssVar("--color-ink") || "#222018";

        if (categoryChart) {
            categoryChart.destroy();
        }

        categoryChart = new Chart(canvas.getContext("2d"), {
            type: "doughnut",
            data: {
                labels: labels,
                datasets: [
                    {
                        data: revValues,
                        backgroundColor: palette,
                        borderWidth: 2
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: {
                        position: "bottom",
                        labels: { color: inkColor }
                    }
                }
            }
        });
    }

    function renderTopVehicles(vehicles) {
        var host = $("#lstTopVehicles").empty();
        if (!vehicles || vehicles.length === 0) {
            host.append($('<p class="small text-muted-ink mb-0"></p>').text("No vehicle bookings recorded yet."));
            return;
        }

        for (var i = 0; i < vehicles.length; i++) {
            var v = vehicles[i];
            var row = $('<div class="p-2 rounded border d-flex justify-content-between align-items-center gap-2"></div>');
            var left = $('<div class="min-w-0"></div>');
            left.append($('<div class="fw-bold small text-truncate"></div>').text("#" + (i + 1) + " " + (v.cBrand || "") + " " + (v.cModelName || "")));
            left.append($('<div class="small text-muted-ink font-monospace"></div>').text((v.cRegistrationNumber || "") + " \u2022 " + (v.city || "Gujarat")));
            var right = $('<span class="rn-spec-chip"></span>').text(RideNowCommon.formatInr(v.dailyRate || 0) + "/day");
            row.append(left).append(right);
            host.append(row);
        }
    }

    function initAuditGrid() {
        auditGrid = $("#dgridAuditLogs").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var q = {
                            page: options.data.page || 1,
                            pageSize: options.data.pageSize || 6,
                            entityName: auditEntityCombo && auditEntityCombo.value() ? auditEntityCombo.value() : null
                        };
                        ApiClient.get("/api/dashboard/audit-logs", q).done(function (res) {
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
                    model: { id: "cAuditLogId" }
                },
                pageSize: 6,
                serverPaging: true
            },
            pageable: {
                buttonCount: 4
            },
            scrollable: false,
            columns: [
                {
                    field: "cAction",
                    title: "Action",
                    template: '<span class="fw-bold font-monospace small">#: cAction #</span>'
                },
                {
                    field: "cEntityName",
                    title: "Module",
                    width: 115,
                    media: "(min-width: 768px)",
                    template: '<span class="rn-spec-chip">#: cEntityName #</span>'
                },
                {
                    field: "cCreatedAt",
                    title: "Timestamp",
                    width: 155,
                    template: function (d) {
                        return kendo.htmlEncode(RideNowCommon.formatDateTimeDisplay(d.cCreatedAt));
                    }
                }
            ]
        }).data("kendoGrid");
    }

    function bindEvents() {
        $("#btnRefreshDashboard").on("click", function () {
            loadDashboardSummary();
            if (auditGrid) {
                auditGrid.dataSource.read();
            }
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        loadDashboardSummary: loadDashboardSummary
    };
})();