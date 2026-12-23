var PricingPage = (function () {
    var rateCardGrid = null;
    var rulesGrid = null;
    var policiesGrid = null;
    var promosGrid = null;

    var rateCardWindow = null;
    var ruleWindow = null;
    var promoWindow = null;
    var policyWindow = null;

    var ruleTypeCombo = null;
    var ruleCategoryCombo = null;
    var ruleStartPicker = null;
    var ruleEndPicker = null;
    var promoFromPicker = null;
    var promoToPicker = null;

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        ruleTypeCombo = $("#cmbRuleType").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Weekend", value: "Weekend" },
                { text: "Festival", value: "Festival" },
                { text: "Demand", value: "Demand" },
                { text: "LongDuration", value: "LongDuration" },
                { text: "AiRecommended", value: "AiRecommended" }
            ],
            value: "Demand"
        }).data("kendoDropDownList");

        ruleCategoryCombo = $("#cmbRuleCategory").kendoDropDownList({
            optionLabel: "All Categories",
            dataTextField: "cCategoryName",
            dataValueField: "cCategoryId",
            dataSource: []
        }).data("kendoDropDownList");

        if ($.fn.kendoDatePicker) {
            ruleStartPicker = $("#txtRuleStartDate").kendoDatePicker({ format: "yyyy-MM-dd" }).data("kendoDatePicker");
            ruleEndPicker = $("#txtRuleEndDate").kendoDatePicker({ format: "yyyy-MM-dd" }).data("kendoDatePicker");
            promoFromPicker = $("#txtPromoValidFrom").kendoDatePicker({ format: "yyyy-MM-dd", value: new Date() }).data("kendoDatePicker");
            var defaultValidTo = new Date();
            defaultValidTo.setMonth(defaultValidTo.getMonth() + 6);
            promoToPicker = $("#txtPromoValidTo").kendoDatePicker({ format: "yyyy-MM-dd", value: defaultValidTo }).data("kendoDatePicker");
        }

        rateCardWindow = $("#wndRateCardEditor").removeClass("d-none").kendoWindow({
            title: "Edit Category Rate Card",
            modal: true,
            visible: false,
            resizable: false,
            width: "540px",
            actions: ["Close"]
        }).data("kendoWindow");

        ruleWindow = $("#wndPricingRuleEditor").removeClass("d-none").kendoWindow({
            title: "Pricing Rule Configuration",
            modal: true,
            visible: false,
            resizable: false,
            width: "660px",
            actions: ["Close"]
        }).data("kendoWindow");

        promoWindow = $("#wndPromoEditor").removeClass("d-none").kendoWindow({
            title: "Promotional Offer Configuration",
            modal: true,
            visible: false,
            resizable: false,
            width: "680px",
            actions: ["Close"]
        }).data("kendoWindow");

        policyWindow = $("#wndPolicyEditor").removeClass("d-none").kendoWindow({
            title: "Update System Rental Policy",
            modal: true,
            visible: false,
            resizable: false,
            width: "480px",
            actions: ["Close"]
        }).data("kendoWindow");

        loadCategoriesForRuleCombo();
        initRateCardsGrid();
        initRulesGrid();
        initPoliciesGrid();
        initPromotionsGrid();
    }

    function loadCategoriesForRuleCombo() {
        ApiClient.get("/api/category").done(function (res) {
            if (res && res.success && Array.isArray(res.data) && ruleCategoryCombo) {
                ruleCategoryCombo.dataSource.data(res.data);
            }
        });
    }

    function initRateCardsGrid() {
        rateCardGrid = $("#dgridRateCards").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        ApiClient.get("/api/pricing/ratecards").done(function (res) {
                            if (res && res.success && Array.isArray(res.data)) {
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
                    model: { id: "cRateCardId" }
                }
            },
            scrollable: false,
            columns: [
                {
                    field: "categoryName",
                    title: "Category",
                    template: '<span class="fw-bold">#: categoryName #</span>'
                },
                {
                    field: "cHourlyRate",
                    title: "Hourly Rate",
                    template: function (d) { return kendo.htmlEncode(RideNowCommon.formatInr(d.cHourlyRate)); }
                },
                {
                    field: "cDailyRate",
                    title: "Daily Rate",
                    template: function (d) { return '<span class="fw-bold">' + kendo.htmlEncode(RideNowCommon.formatInr(d.cDailyRate)) + "</span>"; }
                },
                {
                    field: "cWeeklyRate",
                    title: "Weekly Rate",
                    media: "(min-width: 768px)",
                    template: function (d) { return kendo.htmlEncode(RideNowCommon.formatInr(d.cWeeklyRate)); }
                },
                {
                    field: "cIncludedKmPerDay",
                    title: "Included Distance",
                    media: "(min-width: 992px)",
                    template: "#: cIncludedKmPerDay # km/day (Extra: INR #: cExtraKmRate #/km)"
                },
                {
                    title: "Action",
                    width: 110,
                    template: '<button type="button" class="btn-rn-outline px-2 py-1 btn-edit-ratecard" data-catid="#: cCategoryId #"><i class="bi bi-pencil-square" aria-hidden="true"></i> Edit</button>'
                }
            ]
        }).data("kendoGrid");
    }

    function initRulesGrid() {
        rulesGrid = $("#dgridPricingRules").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var q = {
                            page: options.data.page || 1,
                            pageSize: options.data.pageSize || 10
                        };
                        ApiClient.get("/api/pricing/rules", q).done(function (res) {
                            if (res && res.success && res.data) {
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
                    model: { id: "cPricingRuleId" }
                },
                pageSize: 8,
                serverPaging: true
            },
            pageable: true,
            scrollable: false,
            columns: [
                {
                    field: "cRuleName",
                    title: "Rule Title",
                    template: '<div class="fw-bold">#: cRuleName #</div><div class="small text-muted-ink">#: categoryName #</div>'
                },
                {
                    field: "cRuleType",
                    title: "Type",
                    width: 130,
                    media: "(min-width: 768px)",
                    template: '<span class="rn-spec-chip">#: cRuleType #</span>'
                },
                {
                    field: "cMultiplier",
                    title: "Multiplier",
                    width: 110,
                    template: '<span class="rn-badge rn-badge-accent">#: kendo.toString(cMultiplier, "n2") #x</span>'
                },
                {
                    field: "cIsActive",
                    title: "Active",
                    width: 95,
                    template: function (d) {
                        return d.cIsActive
                            ? '<span class="rn-badge rn-badge-success">Active</span>'
                            : '<span class="rn-badge rn-badge-warning">Paused</span>';
                    }
                },
                {
                    title: "Edit",
                    width: 85,
                    template: '<button type="button" class="btn-rn-outline px-2 py-1 btn-edit-rule" data-id="#: cPricingRuleId #"><i class="bi bi-pencil" aria-hidden="true"></i></button>'
                }
            ]
        }).data("kendoGrid");
    }

    function initPoliciesGrid() {
        policiesGrid = $("#dgridPolicies").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        ApiClient.get("/api/policy").done(function (res) {
                            if (res && res.success && Array.isArray(res.data)) {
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
                    model: { id: "cPolicyId" }
                }
            },
            scrollable: false,
            columns: [
                {
                    field: "cPolicyKey",
                    title: "Policy Key & Purpose",
                    template: '<div class="fw-bold font-monospace small">#: cPolicyKey #</div><div class="small text-muted-ink">#: cDescription #</div>'
                },
                {
                    field: "cPolicyValue",
                    title: "Value",
                    width: 105,
                    template: '<span class="rn-badge rn-badge-primary">#: cPolicyValue #</span>'
                },
                {
                    title: "Edit",
                    width: 80,
                    template: '<button type="button" class="btn-rn-outline px-2 py-1 btn-edit-policy" data-key="#: cPolicyKey #"><i class="bi bi-pencil" aria-hidden="true"></i></button>'
                }
            ]
        }).data("kendoGrid");
    }

    function initPromotionsGrid() {
        promosGrid = $("#dgridPromotions").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var q = {
                            page: options.data.page || 1,
                            pageSize: options.data.pageSize || 10
                        };
                        ApiClient.get("/api/pricing/promotions", q).done(function (res) {
                            if (res && res.success && res.data) {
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
                    model: { id: "cPromotionId" }
                },
                pageSize: 6,
                serverPaging: true
            },
            pageable: true,
            scrollable: false,
            columns: [
                {
                    field: "cPromoCode",
                    title: "Promo Code",
                    width: 145,
                    template: '<span class="fw-bold font-monospace">#: cPromoCode #</span>'
                },
                {
                    field: "cDescription",
                    title: "Offer Terms",
                    media: "(min-width: 768px)",
                    template: "#: cDescription #"
                },
                {
                    field: "cDiscountPercent",
                    title: "Discount",
                    width: 120,
                    template: "#: cDiscountPercent #% (Max INR #: cMaxDiscountAmount #)"
                },
                {
                    field: "cUsedCount",
                    title: "Redemptions",
                    width: 125,
                    media: "(min-width: 992px)",
                    template: "#: cUsedCount # / #: cUsageLimit #"
                },
                {
                    field: "cIsActive",
                    title: "Status",
                    width: 100,
                    template: function (d) {
                        return d.cIsActive
                            ? '<span class="rn-badge rn-badge-success">Active</span>'
                            : '<span class="rn-badge rn-badge-warning">Inactive</span>';
                    }
                },
                {
                    title: "Edit",
                    width: 85,
                    template: '<button type="button" class="btn-rn-outline px-2 py-1 btn-edit-promo" data-id="#: cPromotionId #"><i class="bi bi-pencil" aria-hidden="true"></i></button>'
                }
            ]
        }).data("kendoGrid");
    }

    function openRateCardModal(categoryid) {
        $("#lblRateCardAlert").addClass("d-none").text("");
        if (!rateCardGrid) {
            return;
        }
        var data = rateCardGrid.dataSource.data();
        var item = null;
        for (var i = 0; i < data.length; i++) {
            if (data[i].cCategoryId === categoryid) {
                item = data[i];
                break;
            }
        }
        if (!item) {
            return;
        }

        $("#txtRateCardId").val(String(item.cRateCardId));
        $("#txtRateCategoryId").val(String(item.cCategoryId));
        $("#txtRateCategoryName").val(item.categoryName || "");
        $("#txtHourlyRate").val(item.cHourlyRate);
        $("#txtDailyRate").val(item.cDailyRate);
        $("#txtWeeklyRate").val(item.cWeeklyRate);
        $("#txtExtraKmRate").val(item.cExtraKmRate);
        $("#txtIncludedKmPerDay").val(item.cIncludedKmPerDay);

        rateCardWindow.center().open();
    }

    function saveRateCard() {
        $("#lblRateCardAlert").addClass("d-none").text("");
        var catId = parseInt($("#txtRateCategoryId").val(), 10) || 0;
        var payload = {
            cRateCardId: parseInt($("#txtRateCardId").val(), 10) || 0,
            cCategoryId: catId,
            cHourlyRate: parseFloat($("#txtHourlyRate").val()) || 100,
            cDailyRate: parseFloat($("#txtDailyRate").val()) || 1000,
            cWeeklyRate: parseFloat($("#txtWeeklyRate").val()) || 6000,
            cExtraKmRate: parseFloat($("#txtExtraKmRate").val()) || 10,
            cIncludedKmPerDay: parseInt($("#txtIncludedKmPerDay").val(), 10) || 250
        };

        ApiClient.put("/api/pricing/ratecards/" + catId, payload).done(function (res) {
            if (res && res.success) {
                rateCardWindow.close();
                rateCardGrid.dataSource.read();
                RideNowCommon.showToast(res.message || "Category rate card updated.", "success");
            }
        }).fail(function (jqxhr) {
            $("#lblRateCardAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function openRuleModal(ruleid) {
        $("#lblPricingRuleAlert").addClass("d-none").text("");
        $("#frmPricingRule")[0].reset();

        if (!ruleid) {
            $("#txtPricingRuleId").val("0");
            $("#txtRuleMultiplier").val("1.15");
            $("#txtRulePriority").val("1");
            $("#chkRuleIsActive").prop("checked", true);
            if (ruleTypeCombo) {
                ruleTypeCombo.value("Demand");
            }
            if (ruleCategoryCombo) {
                ruleCategoryCombo.value("");
            }
            if (ruleStartPicker) {
                ruleStartPicker.value(null);
            }
            if (ruleEndPicker) {
                ruleEndPicker.value(null);
            }
            ruleWindow.title("Create Dynamic Pricing Rule").center().open();
            return;
        }

        var data = rulesGrid.dataSource.data();
        var item = null;
        for (var i = 0; i < data.length; i++) {
            if (data[i].cPricingRuleId === ruleid) {
                item = data[i];
                break;
            }
        }
        if (!item) {
            return;
        }

        $("#txtPricingRuleId").val(String(item.cPricingRuleId));
        $("#txtRuleName").val(item.cRuleName || "");
        $("#txtRuleMultiplier").val(item.cMultiplier || 1.0);
        $("#txtRuleMinDays").val(item.cMinDurationDays || "");
        $("#txtRulePriority").val(item.cPriority || 1);
        $("#chkRuleIsActive").prop("checked", Boolean(item.cIsActive));

        if (ruleTypeCombo) {
            ruleTypeCombo.value(item.cRuleType || "Demand");
        }
        if (ruleCategoryCombo) {
            ruleCategoryCombo.value(item.cCategoryId ? String(item.cCategoryId) : "");
        }
        if (ruleStartPicker) {
            ruleStartPicker.value(item.cStartDate ? new Date(item.cStartDate) : null);
        }
        if (ruleEndPicker) {
            ruleEndPicker.value(item.cEndDate ? new Date(item.cEndDate) : null);
        }

        ruleWindow.title("Edit Pricing Rule").center().open();
    }

    function savePricingRule() {
        $("#lblPricingRuleAlert").addClass("d-none").text("");
        var ruleId = parseInt($("#txtPricingRuleId").val(), 10) || 0;
        var catVal = ruleCategoryCombo && ruleCategoryCombo.value() ? parseInt(ruleCategoryCombo.value(), 10) : null;
        var minDaysVal = parseInt($("#txtRuleMinDays").val(), 10);

        var payload = {
            cPricingRuleId: ruleId,
            cCategoryId: catVal,
            cRuleName: $.trim($("#txtRuleName").val()),
            cRuleType: ruleTypeCombo ? ruleTypeCombo.value() : "Demand",
            cMultiplier: parseFloat($("#txtRuleMultiplier").val()) || 1.0,
            cStartDate: ruleStartPicker && ruleStartPicker.value() ? kendo.toString(ruleStartPicker.value(), "yyyy-MM-dd") : null,
            cEndDate: ruleEndPicker && ruleEndPicker.value() ? kendo.toString(ruleEndPicker.value(), "yyyy-MM-dd") : null,
            cMinDurationDays: isNaN(minDaysVal) ? null : minDaysVal,
            cPriority: parseInt($("#txtRulePriority").val(), 10) || 1,
            cIsActive: $("#chkRuleIsActive").is(":checked")
        };

        var req = ruleId > 0
            ? ApiClient.put("/api/pricing/rules/" + ruleId, payload)
            : ApiClient.post("/api/pricing/rules", payload);

        req.done(function (res) {
            if (res && res.success) {
                ruleWindow.close();
                rulesGrid.dataSource.read();
                RideNowCommon.showToast(res.message, "success");
            }
        }).fail(function (jqxhr) {
            $("#lblPricingRuleAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function openPromoModal(promoid) {
        $("#lblPromoAlert").addClass("d-none").text("");
        $("#frmPromo")[0].reset();

        if (!promoid) {
            $("#txtPromotionId").val("0");
            $("#txtPromoPercent").val("10");
            $("#txtPromoMaxAmt").val("1500");
            $("#txtPromoMinBooking").val("2500");
            $("#txtPromoLimit").val("500");
            $("#chkPromoIsActive").prop("checked", true);
            promoWindow.title("Create Promotional Code").center().open();
            return;
        }

        var data = promosGrid.dataSource.data();
        var item = null;
        for (var i = 0; i < data.length; i++) {
            if (data[i].cPromotionId === promoid) {
                item = data[i];
                break;
            }
        }
        if (!item) {
            return;
        }

        $("#txtPromotionId").val(String(item.cPromotionId));
        $("#txtPromoCodeModal").val(item.cPromoCode || "");
        $("#txtPromoDesc").val(item.cDescription || "");
        $("#txtPromoPercent").val(item.cDiscountPercent || 10);
        $("#txtPromoMaxAmt").val(item.cMaxDiscountAmount || 1500);
        $("#txtPromoMinBooking").val(item.cMinBookingAmount || 0);
        $("#txtPromoLimit").val(item.cUsageLimit || 500);
        $("#chkPromoIsActive").prop("checked", Boolean(item.cIsActive));

        if (promoFromPicker && item.cValidFrom) {
            promoFromPicker.value(new Date(item.cValidFrom));
        }
        if (promoToPicker && item.cValidTo) {
            promoToPicker.value(new Date(item.cValidTo));
        }

        promoWindow.title("Edit Promotional Code").center().open();
    }

    function savePromotion() {
        $("#lblPromoAlert").addClass("d-none").text("");
        var promoId = parseInt($("#txtPromotionId").val(), 10) || 0;
        var fromDate = promoFromPicker && promoFromPicker.value() ? promoFromPicker.value() : new Date();
        var toDate = promoToPicker && promoToPicker.value() ? promoToPicker.value() : new Date(Date.now() + 86400000 * 90);

        var payload = {
            cPromotionId: promoId,
            cPromoCode: $.trim($("#txtPromoCodeModal").val()).toUpperCase(),
            cDescription: $.trim($("#txtPromoDesc").val()),
            cDiscountPercent: parseFloat($("#txtPromoPercent").val()) || 10,
            cMaxDiscountAmount: parseFloat($("#txtPromoMaxAmt").val()) || 1000,
            cMinBookingAmount: parseFloat($("#txtPromoMinBooking").val()) || 0,
            cUsageLimit: parseInt($("#txtPromoLimit").val(), 10) || 500,
            cValidFrom: fromDate.toISOString(),
            cValidTo: toDate.toISOString(),
            cIsActive: $("#chkPromoIsActive").is(":checked")
        };

        var req = promoId > 0
            ? ApiClient.put("/api/pricing/promotions/" + promoId, payload)
            : ApiClient.post("/api/pricing/promotions", payload);

        req.done(function (res) {
            if (res && res.success) {
                promoWindow.close();
                promosGrid.dataSource.read();
                RideNowCommon.showToast(res.message, "success");
            }
        }).fail(function (jqxhr) {
            $("#lblPromoAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function openPolicyModal(policykey) {
        $("#lblPolicyAlert").addClass("d-none").text("");
        var data = policiesGrid.dataSource.data();
        var item = null;
        for (var i = 0; i < data.length; i++) {
            if (data[i].cPolicyKey === policykey) {
                item = data[i];
                break;
            }
        }
        if (!item) {
            return;
        }

        $("#txtPolicyKey").val(item.cPolicyKey);
        $("#txtPolicyDescReadonly").val(item.cDescription);
        $("#txtPolicyValue").val(item.cPolicyValue);
        policyWindow.center().open();
    }

    function savePolicy() {
        $("#lblPolicyAlert").addClass("d-none").text("");
        var key = $.trim($("#txtPolicyKey").val());
        var val = $.trim($("#txtPolicyValue").val());
        var desc = $.trim($("#txtPolicyDescReadonly").val());

        ApiClient.put("/api/policy/" + encodeURIComponent(key), {
            cPolicyKey: key,
            cPolicyValue: val,
            cDescription: desc
        }).done(function (res) {
            if (res && res.success) {
                policyWindow.close();
                policiesGrid.dataSource.read();
                RideNowCommon.showToast(res.message, "success");
            }
        }).fail(function (jqxhr) {
            $("#lblPolicyAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function bindEvents() {
        $("#dgridRateCards").on("click", ".btn-edit-ratecard", function () {
            openRateCardModal(parseInt($(this).data("catid"), 10));
        });
        $("#btnCancelRateCard").on("click", function () { rateCardWindow.close(); });
        $("#btnSaveRateCard").on("click", function () { saveRateCard(); });

        $("#btnOpenAddRule").on("click", function () { openRuleModal(0); });
        $("#dgridPricingRules").on("click", ".btn-edit-rule", function () {
            openRuleModal(parseInt($(this).data("id"), 10));
        });
        $("#btnCancelRule").on("click", function () { ruleWindow.close(); });
        $("#btnSaveRule").on("click", function () { savePricingRule(); });

        $("#btnOpenAddPromo").on("click", function () { openPromoModal(0); });
        $("#dgridPromotions").on("click", ".btn-edit-promo", function () {
            openPromoModal(parseInt($(this).data("id"), 10));
        });
        $("#btnCancelPromo").on("click", function () { promoWindow.close(); });
        $("#btnSavePromo").on("click", function () { savePromotion(); });

        $("#dgridPolicies").on("click", ".btn-edit-policy", function () {
            openPolicyModal($(this).data("key"));
        });
        $("#btnCancelPolicy").on("click", function () { policyWindow.close(); });
        $("#btnSavePolicy").on("click", function () { savePolicy(); });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        openRateCardModal: openRateCardModal
    };
})();