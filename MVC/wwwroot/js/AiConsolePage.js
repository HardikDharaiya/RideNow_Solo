var AiConsolePage = (function () {
    var categoryCombo = null;
    var forecastChart = null;
    var lastForecastPayload = null;
    var activeInsightId = 0;

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        categoryCombo = $("#cmbAiCategory").kendoDropDownList({
            dataTextField: "cCategoryName",
            dataValueField: "cCategoryId",
            dataSource: [],
            change: function () {
                loadForecast();
            }
        }).data("kendoDropDownList");

        loadCategories();
        loadInsightsHistory();

        $(document).on("ridenow:themechanged", function () {
            if (lastForecastPayload) {
                renderForecastChart(lastForecastPayload);
            }
        });

        $(window).on("resize", function () {
            if (forecastChart) {
                forecastChart.resize();
            }
        });
    }

    function loadCategories() {
        ApiClient.get("/api/category").done(function (res) {
            if (res && res.success && Array.isArray(res.data) && categoryCombo) {
                categoryCombo.dataSource.data(res.data);
                categoryCombo.value("3");
                loadForecast();
            }
        });
    }

    function getSelectedCategoryId() {
        if (categoryCombo && categoryCombo.value()) {
            return parseInt(categoryCombo.value(), 10) || 3;
        }
        return 3;
    }

    function loadForecast() {
        $("#lblAiAlert").addClass("d-none").text("");
        var catId = getSelectedCategoryId();

        ApiClient.get("/api/ai/forecast/" + catId, { horizonDays: 14 }).done(function (res) {
            if (res && res.success && res.data) {
                lastForecastPayload = res.data;
                $("#lblChartCategoryChip").text(res.data.category_name || "Category");
                $("#lblKpiDemandScore").text(Number(res.data.average_predicted_demand_score || 0).toFixed(1) + " / 100");
                $("#lblKpiHoldoutMape").text(Number(res.data.holdout_mape_percent || 0).toFixed(2) + "%");
                renderForecastChart(res.data);
            }
        }).fail(function (jqxhr) {
            $("#lblAiAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function renderForecastChart(forecastdata) {
        if (!window.Chart) {
            return;
        }

        var canvas = document.getElementById("cnvDemandForecast");
        if (!canvas) {
            return;
        }

        var points = Array.isArray(forecastdata.forecast) ? forecastdata.forecast : [];
        var labels = [];
        var utilSeries = [];
        var bookingSeries = [];

        for (var i = 0; i < points.length; i++) {
            var pt = points[i];
            var tag = pt.is_festival ? " *" : (pt.is_weekend ? " (W)" : "");
            labels.push(String(pt.forecast_date || "").substring(5) + tag);
            utilSeries.push(Number(pt.predicted_utilization_percent || 0));
            bookingSeries.push(Number(pt.predicted_bookings || 0));
        }

        var primaryColor = RideNowCommon.getCssVar("--color-primary") || "#B94A26";
        var secondaryColor = RideNowCommon.getCssVar("--color-secondary") || "#3E513C";
        var inkColor = RideNowCommon.getCssVar("--color-ink") || "#222018";
        var borderColor = RideNowCommon.getCssVar("--color-border") || "#D2C6B0";

        if (forecastChart) {
            forecastChart.destroy();
        }

        forecastChart = new Chart(canvas.getContext("2d"), {
            type: "line",
            data: {
                labels: labels,
                datasets: [
                    {
                        label: "Predicted Utilization (%)",
                        data: utilSeries,
                        borderColor: primaryColor,
                        backgroundColor: "rgba(185, 74, 38, 0.18)",
                        fill: true,
                        tension: 0.32,
                        yAxisID: "yUtil"
                    },
                    {
                        label: "Predicted Daily Bookings",
                        data: bookingSeries,
                        borderColor: secondaryColor,
                        backgroundColor: secondaryColor,
                        borderDash: [6, 4],
                        fill: false,
                        tension: 0.25,
                        yAxisID: "yBookings"
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                interaction: { mode: "index", intersect: false },
                plugins: {
                    legend: { labels: { color: inkColor } }
                },
                scales: {
                    x: {
                        ticks: { color: inkColor },
                        grid: { color: borderColor }
                    },
                    yUtil: {
                        type: "linear",
                        position: "left",
                        min: 0,
                        max: 100,
                        ticks: { color: inkColor },
                        grid: { color: borderColor },
                        title: { display: true, text: "Utilization %", color: inkColor }
                    },
                    yBookings: {
                        type: "linear",
                        position: "right",
                        min: 0,
                        ticks: { color: inkColor },
                        grid: { drawOnChartArea: false },
                        title: { display: true, text: "Bookings / Day", color: inkColor }
                    }
                }
            }
        });
    }

    function generateRecommendation() {
        $("#lblAiAlert").addClass("d-none").text("");
        var catId = getSelectedCategoryId();

        $("#btnRunAiRecommend").prop("disabled", true);
        $("#lblBtnRunAi").text("Analyzing...");

        ApiClient.post("/api/ai/recommend/" + catId, {}).done(function (res) {
            $("#btnRunAiRecommend").prop("disabled", false);
            $("#lblBtnRunAi").text("Recommend price");

            if (res && res.success && res.data) {
                renderLatestRecommendation(res.data);
                RideNowCommon.showToast(res.message || RideNowMessages.aiRecommendationGenerated, "success");
                loadInsightsHistory();
            }
        }).fail(function (jqxhr) {
            $("#btnRunAiRecommend").prop("disabled", false);
            $("#lblBtnRunAi").text("Recommend price");
            $("#lblAiAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function renderLatestRecommendation(insight) {
        activeInsightId = insight.cAiInsightId || 0;
        var isNim = insight.cSource === "nvidia-nim";
        var sourceLabel = isNim ? "NVIDIA NIM: nemotron-3.5-bolt-e4b" : "Deterministic Rules Fallback";
        var sourceClass = isNim ? "rn-badge-primary" : "rn-badge-warning";

        $("#lblRecCategoryBadge").text((insight.categoryName || "Category") + " \u2022 #" + activeInsightId);
        $("#lblRecSourceBadge").removeClass("rn-badge-primary rn-badge-warning").addClass(sourceClass).text(sourceLabel);
        $("#lblKpiActiveSource").removeClass("rn-badge-primary rn-badge-warning").addClass(sourceClass).text(sourceLabel);

        $("#lblKpiLatestMultiplier").text(Number(insight.cRecommendedMultiplier || 1).toFixed(2) + "x");
        $("#lblKpiDemandScore").text(Number(insight.cPredictedDemandScore || 0).toFixed(1) + " / 100");
        $("#lblKpiHoldoutMape").text(Number(insight.cMapePercent || 0).toFixed(2) + "%");

        $("#lblRecCurrentDaily").text(RideNowCommon.formatInr(insight.currentBaseDailyRate || 0));
        $("#lblRecMultiplier").text(Number(insight.cRecommendedMultiplier || 1).toFixed(2) + "x");
        $("#lblRecSuggestedDaily").text(RideNowCommon.formatInr(insight.cRecommendedDailyRate || 0));
        $("#lblRecRationale").text(insight.cRationale || "-");
        $("#lblRecAllocation").text(insight.cAllocationAdvice || "-");

        if (insight.cStatus === "Pending") {
            $("#pnlLatestDecisionButtons").removeClass("d-none");
        } else {
            $("#pnlLatestDecisionButtons").addClass("d-none");
        }
    }

    function loadInsightsHistory() {
        ApiClient.get("/api/ai/insights", { page: 1, pageSize: 10 }).done(function (res) {
            var container = $("#lstAiInsights").empty();
            if (!res || !res.success || !res.data || !Array.isArray(res.data.data) || res.data.data.length === 0) {
                $("#lblInsightsCountChip").text("0 insights");
                container.append($('<p class="small text-muted-ink mb-0"></p>').text("No AI pricing recommendations have been generated yet. Select a category above and click Recommend price."));
                return;
            }

            var items = res.data.data;
            $("#lblInsightsCountChip").text((res.data.total || items.length) + " insights");

            if (activeInsightId === 0 && items.length > 0) {
                renderLatestRecommendation(items[0]);
            }

            for (var i = 0; i < items.length; i++) {
                var item = items[i];
                var card = $('<article class="p-3 rounded border"></article>');
                var topRow = $('<div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2"></div>');

                var leftMeta = $('<div class="d-flex flex-wrap align-items-center gap-2"></div>');
                leftMeta.append($('<strong class="small"></strong>').text((item.categoryName || "Category") + " \u2022 " + Number(item.cRecommendedMultiplier).toFixed(2) + "x (" + RideNowCommon.formatInr(item.cRecommendedDailyRate) + "/day)"));
                leftMeta.append($('<span class="rn-badge ' + (item.cSource === "nvidia-nim" ? "rn-badge-primary" : "rn-badge-warning") + '"></span>').text(item.cSource === "nvidia-nim" ? "NVIDIA NIM" : "Rules Fallback"));

                var statusCls = item.cStatus === "Accepted" ? "rn-badge-success" : (item.cStatus === "Rejected" ? "rn-badge-danger" : "rn-badge-accent");
                var statusBadge = $('<span class="rn-badge ' + statusCls + '"></span>').text(item.cStatus);
                topRow.append(leftMeta).append(statusBadge);

                var rationaleP = $('<p class="small text-muted-ink mb-2"></p>').text(item.cRationale || "");
                var bottomRow = $('<div class="d-flex flex-wrap justify-content-between align-items-center gap-2"></div>');
                bottomRow.append($('<span class="small text-muted-ink"></span>').text("Demand: " + Number(item.cPredictedDemandScore).toFixed(1) + "/100 \u2022 MAPE: " + Number(item.cMapePercent).toFixed(2) + "% \u2022 " + RideNowCommon.formatDateTimeDisplay(item.cCreatedAt)));

                if (item.cStatus === "Pending") {
                    var btnWrap = $('<div class="d-flex gap-2"></div>');
                    var btnAcc = $('<button type="button" class="btn-rn-primary px-2 py-1 small btn-accept-row"></button>')
                        .attr("data-id", String(item.cAiInsightId))
                        .text("Accept & Apply");
                    var btnRej = $('<button type="button" class="btn-rn-outline px-2 py-1 small btn-reject-row"></button>')
                        .attr("data-id", String(item.cAiInsightId))
                        .text("Reject");
                    btnWrap.append(btnAcc).append(btnRej);
                    bottomRow.append(btnWrap);
                }

                card.append(topRow).append(rationaleP).append(bottomRow);
                container.append(card);
            }
        });
    }

    function submitDecision(insightid, acceptflag) {
        if (!insightid) {
            return;
        }

        ApiClient.post("/api/ai/insights/" + insightid + "/decision", {
            accept: acceptflag,
            adminNotes: acceptflag ? "Accepted from Admin AI Console" : "Rejected from Admin AI Console"
        }).done(function (res) {
            if (res && res.success) {
                RideNowCommon.showToast(res.message || (acceptflag ? RideNowMessages.aiRecommendationAccepted : RideNowMessages.aiRecommendationRejected), "success");
                if (res.data) {
                    renderLatestRecommendation(res.data);
                }
                loadInsightsHistory();
            }
        }).fail(function (jqxhr) {
            RideNowCommon.showToast(ApiClient.extractErrorMessage(jqxhr), "error");
        });
    }

    function bindEvents() {
        $("#btnRefreshForecast").on("click", function () {
            loadForecast();
        });

        $("#btnRunAiRecommend").on("click", function () {
            generateRecommendation();
        });

        $("#btnAcceptInsight").on("click", function () {
            submitDecision(activeInsightId, true);
        });

        $("#btnRejectInsight").on("click", function () {
            submitDecision(activeInsightId, false);
        });

        $("#lstAiInsights").on("click", ".btn-accept-row", function () {
            submitDecision(parseInt($(this).attr("data-id"), 10), true);
        });

        $("#lstAiInsights").on("click", ".btn-reject-row", function () {
            submitDecision(parseInt($(this).attr("data-id"), 10), false);
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        loadForecast: loadForecast
    };
})();