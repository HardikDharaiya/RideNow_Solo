var InventoryPage = (function () {
    var vehicleGrid = null;
    var vehicleWindow = null;
    var filterCategoryCombo = null;
    var filterStatusCombo = null;
    var modalCategoryCombo = null;
    var modalStatusCombo = null;
    var modalTransmissionCombo = null;
    var modalFuelCombo = null;
    var modalServiceDatePicker = null;
    var modalHubWidget = null;
    var validator = null;

    function initControls() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        filterCategoryCombo = $("#cmbFilterCategory").kendoDropDownList({
            optionLabel: "All categories",
            dataTextField: "cCategoryName",
            dataValueField: "cCategoryId",
            dataSource: []
        }).data("kendoDropDownList");

        filterStatusCombo = $("#cmbFilterStatus").kendoDropDownList({
            optionLabel: "All statuses",
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Available", value: "Available" },
                { text: "Rented", value: "Rented" },
                { text: "Maintenance", value: "Maintenance" },
                { text: "Retired", value: "Retired" }
            ]
        }).data("kendoDropDownList");

        modalCategoryCombo = $("#cmbCategory").kendoDropDownList({
            optionLabel: "Select category",
            dataTextField: "cCategoryName",
            dataValueField: "cCategoryId",
            dataSource: []
        }).data("kendoDropDownList");

        modalStatusCombo = $("#cmbStatus").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Available", value: "Available" },
                { text: "Rented", value: "Rented" },
                { text: "Maintenance", value: "Maintenance" },
                { text: "Retired", value: "Retired" }
            ],
            value: "Available"
        }).data("kendoDropDownList");

        modalTransmissionCombo = $("#cmbTransmission").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Automatic", value: "Automatic" },
                { text: "Manual", value: "Manual" }
            ],
            value: "Automatic"
        }).data("kendoDropDownList");

        modalFuelCombo = $("#cmbFuelType").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Petrol", value: "Petrol" },
                { text: "Diesel", value: "Diesel" },
                { text: "Electric", value: "Electric" },
                { text: "Hybrid", value: "Hybrid" },
                { text: "CNG", value: "CNG" }
            ],
            value: "Petrol"
        }).data("kendoDropDownList");

        modalServiceDatePicker = $("#txtLastServiceDate").kendoDatePicker({
            format: "yyyy-MM-dd",
            value: new Date()
        }).data("kendoDatePicker");

        modalHubWidget = $("#clpModalHub").kendoCityLocationPicker({
            cityPlaceholder: "Select Gujarat city",
            locationPlaceholder: "Select pickup hub"
        }).data("kendoCityLocationPicker");

        vehicleWindow = $("#wndVehicleEditor").removeClass("d-none").kendoWindow({
            title: "Add Vehicle to Fleet",
            modal: true,
            visible: false,
            resizable: false,
            width: "820px",
            actions: ["Close"]
        }).data("kendoWindow");

        loadCategories();
    }

    function loadCategories() {
        ApiClient.get("/api/category").done(function (response) {
            if (response && response.success && Array.isArray(response.data)) {
                if (filterCategoryCombo) {
                    filterCategoryCombo.dataSource.data(response.data);
                }
                if (modalCategoryCombo) {
                    modalCategoryCombo.dataSource.data(response.data);
                }
            }
        });
    }

    function initValidation() {
        $.validator.addMethod("indianPlateRegex", function (value, element) {
            return this.optional(element) || /^[A-Z]{2}-[0-9]{2}-[A-Z]{1,2}-[0-9]{4}$/.test(value.toUpperCase());
        }, RideNowMessages.formatRegistrationPlate);

        $.validator.addMethod("vehicleImageExtension", function (value, element) {
            if (!element || !element.files || element.files.length === 0) {
                return true;
            }
            var fileName = (element.files[0].name || "").toLowerCase();
            return /\.(jpg|jpeg|png|webp)$/.test(fileName);
        }, RideNowMessages.fileUploadExtensionNotAllowed);

        $.validator.addMethod("vehicleImageSize", function (value, element) {
            if (!element || !element.files || element.files.length === 0) {
                return true;
            }
            return element.files[0].size <= 5242880;
        }, RideNowMessages.fileUploadSizeExceeded);

        validator = $("#frmVehicleEditor").validate({
            errorElement: "label",
            errorClass: "error",
            rules: {
                txtRegistrationNumber: {
                    required: true,
                    indianPlateRegex: true
                },
                txtBrand: {
                    required: true,
                    minlength: 2,
                    maxlength: 60
                },
                txtModelName: {
                    required: true,
                    minlength: 1,
                    maxlength: 80
                },
                txtManufactureYear: {
                    required: true,
                    min: 2018,
                    max: 2030
                },
                txtColor: {
                    required: true,
                    minlength: 2,
                    maxlength: 40
                },
                txtMileageKm: {
                    required: true,
                    min: 0
                },
                txtPrimaryImageFile: {
                    accept: false,
                    vehicleImageExtension: true,
                    vehicleImageSize: true
                }
            },
            messages: {
                txtRegistrationNumber: {
                    required: RideNowMessages.requiredRegistrationPlate,
                    indianPlateRegex: RideNowMessages.formatRegistrationPlate
                },
                txtPrimaryImageFile: {
                    vehicleImageExtension: RideNowMessages.fileUploadExtensionNotAllowed,
                    vehicleImageSize: RideNowMessages.fileUploadSizeExceeded
                }
            }
        });
    }

    function initGrid() {
        vehicleGrid = $("#dgridVehicleList").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var queryParams = {
                            page: options.data.page || 1,
                            pageSize: options.data.pageSize || 10,
                            search: $.trim($("#txtFilterSearch").val()) || null,
                            categoryId: filterCategoryCombo && filterCategoryCombo.value() ? parseInt(filterCategoryCombo.value(), 10) : null,
                            status: filterStatusCombo && filterStatusCombo.value() ? filterStatusCombo.value() : null
                        };

                        if (options.data.sort && options.data.sort.length > 0) {
                            queryParams.sortField = options.data.sort[0].field;
                            queryParams.sortDir = options.data.sort[0].dir;
                        }

                        ApiClient.get("/api/vehicle", queryParams).done(function (res) {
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
                    model: {
                        id: "cVehicleId"
                    }
                },
                pageSize: 10,
                serverPaging: true,
                serverSorting: true
            },
            pageable: {
                refresh: true,
                pageSizes: [10, 20, 40],
                buttonCount: 5
            },
            sortable: true,
            scrollable: false,
            columns: [
                {
                    field: "cPrimaryImage",
                    title: "Photo",
                    width: 82,
                    sortable: false,
                    template: function (dataitem) {
                        var imgPath = dataitem.cPrimaryImage || "/assets/vehicles/placeholder-car.svg";
                        var fullImg = imgPath.indexOf("/uploads/") === 0 ? ApiClient.buildUrl(imgPath) : imgPath;
                        var safeAlt = kendo.htmlEncode((dataitem.cBrand || "") + " " + (dataitem.cModelName || ""));
                        return '<img src="' + kendo.htmlEncode(fullImg) + '" alt="' + safeAlt + '" width="58" height="36" class="rounded border" style="object-fit:cover;" loading="lazy" />';
                    }
                },
                {
                    field: "cRegistrationNumber",
                    title: "Plate Number",
                    width: 150,
                    template: '<span class="fw-bold font-monospace">#: cRegistrationNumber #</span>'
                },
                {
                    field: "cBrand",
                    title: "Vehicle & Model",
                    template: '<div class="fw-bold">#: cBrand # #: cModelName #</div><div class="small text-muted-ink">#: cManufactureYear # &bull; #: cColor #</div>'
                },
                {
                    field: "categoryName",
                    title: "Category",
                    width: 120,
                    media: "(min-width: 768px)",
                    template: '<span class="rn-spec-chip">#: categoryName #</span>'
                },
                {
                    field: "city",
                    title: "Gujarat Hub",
                    media: "(min-width: 992px)",
                    template: '<div class="fw-semibold">#: city #</div><div class="small text-muted-ink">#: locationName #</div>'
                },
                {
                    field: "dailyRate",
                    title: "Daily Rate",
                    width: 120,
                    media: "(min-width: 768px)",
                    template: function (dataitem) {
                        return '<span class="fw-bold">' + kendo.htmlEncode(RideNowCommon.formatInr(dataitem.dailyRate)) + "</span>";
                    }
                },
                {
                    field: "cMileageKm",
                    title: "Odometer",
                    width: 115,
                    media: "(min-width: 1024px)",
                    template: "#: kendo.toString(cMileageKm, 'n0') # km"
                },
                {
                    field: "cStatus",
                    title: "Status",
                    width: 125,
                    template: function (dataitem) {
                        var st = dataitem.cStatus || "Available";
                        var cls = "rn-badge-success";
                        if (st === "Rented") {
                            cls = "rn-badge-primary";
                        } else if (st === "Maintenance") {
                            cls = "rn-badge-warning";
                        } else if (st === "Retired") {
                            cls = "rn-badge-danger";
                        }
                        return '<span class="rn-badge ' + cls + '">' + kendo.htmlEncode(st) + "</span>";
                    }
                },
                {
                    title: "Actions",
                    width: 145,
                    sortable: false,
                    template: '<div class="d-flex gap-1"><button type="button" class="btn-rn-outline px-2 py-1 btn-edit-vehicle" data-id="#: cVehicleId #" title="Edit vehicle"><i class="bi bi-pencil-square" aria-hidden="true"></i></button><button type="button" class="btn-rn-danger px-2 py-1 btn-delete-vehicle" data-id="#: cVehicleId #" title="Retire vehicle"><i class="bi bi-trash3" aria-hidden="true"></i></button></div>'
                }
            ]
        }).data("kendoGrid");
    }

    function resetModalState() {
        $("#lblVehicleModalAlert").addClass("d-none").text("");
        if (validator) {
            validator.resetForm();
        }
        $("#frmVehicleEditor .error").removeClass("error");
        $("#frmVehicleEditor")[0].reset();
        $("#txtVehicleId").val("0");
        $("#txtPrimaryImageFile").val("");
    }

    function openAddModal() {
        resetModalState();
        if (modalCategoryCombo) {
            modalCategoryCombo.value("3");
        }
        if (modalStatusCombo) {
            modalStatusCombo.value("Available");
        }
        if (modalTransmissionCombo) {
            modalTransmissionCombo.value("Automatic");
        }
        if (modalFuelCombo) {
            modalFuelCombo.value("Diesel");
        }
        if (modalServiceDatePicker) {
            modalServiceDatePicker.value(new Date());
        }
        if (modalHubWidget) {
            modalHubWidget.setValues("Surat", 1);
        }

        if (vehicleWindow) {
            vehicleWindow.title("Add New Vehicle to Fleet");
            vehicleWindow.center().open();
        }
    }

    function openEditModal(vehicleid) {
        resetModalState();

        ApiClient.get("/api/vehicle/" + vehicleid).done(function (res) {
            if (!res || !res.success || !res.data) {
                return;
            }
            var v = res.data;
            $("#txtVehicleId").val(String(v.cVehicleId));
            $("#txtRegistrationNumber").val(v.cRegistrationNumber || "");
            $("#txtBrand").val(v.cBrand || "");
            $("#txtModelName").val(v.cModelName || "");
            $("#txtManufactureYear").val(v.cManufactureYear || 2024);
            $("#txtColor").val(v.cColor || "");
            $("#txtFuelPercent").val(v.cFuelPercent !== undefined ? v.cFuelPercent : 100);
            $("#txtMileageKm").val(v.cMileageKm || 0);
            $("#txtLastServiceMileageKm").val(v.cLastServiceMileageKm || 0);

            if (modalCategoryCombo) {
                modalCategoryCombo.value(String(v.cCategoryId));
            }
            if (modalStatusCombo) {
                modalStatusCombo.value(v.cStatus || "Available");
            }
            if (modalServiceDatePicker && v.cLastServiceDate) {
                modalServiceDatePicker.value(new Date(v.cLastServiceDate));
            }
            if (modalHubWidget) {
                modalHubWidget.setValues(v.city || "", v.cLocationId);
            }

            var specsObj = {};
            try {
                specsObj = v.cSpecs ? JSON.parse(v.cSpecs) : {};
            } catch (err) {
                specsObj = {};
            }

            if (modalTransmissionCombo) {
                modalTransmissionCombo.value(specsObj.transmission || "Automatic");
            }
            if (modalFuelCombo) {
                modalFuelCombo.value(specsObj.fuelType || "Petrol");
            }
            $("#txtSeats").val(specsObj.seats || 5);
            $("#txtLuggageBags").val(specsObj.luggageBags || 3);
            $("#txtHorsepower").val(specsObj.horsepower || 115);
            $("#txtSpecMileageKmpl").val(specsObj.mileageKmpl || 18.5);

            var featArr = [];
            try {
                featArr = v.cFeatures ? JSON.parse(v.cFeatures) : [];
            } catch (err) {
                featArr = [];
            }

            $(".chk-vehicle-feature").each(function () {
                var chkVal = $(this).val();
                $(this).prop("checked", featArr.indexOf(chkVal) !== -1);
            });

            if (vehicleWindow) {
                vehicleWindow.title("Edit Vehicle: " + (v.cRegistrationNumber || ""));
                vehicleWindow.center().open();
            }
        });
    }

    function saveVehicle() {
        $("#lblVehicleModalAlert").addClass("d-none").text("");

        if (!$("#frmVehicleEditor").valid()) {
            return;
        }

        var categoryIdVal = modalCategoryCombo ? parseInt(modalCategoryCombo.value(), 10) : 0;
        var locationIdVal = modalHubWidget ? modalHubWidget.getLocationId() : null;

        if (!categoryIdVal || !locationIdVal) {
            $("#lblVehicleModalAlert").text(RideNowMessages.validationSummaryError).removeClass("d-none");
            return;
        }

        var specsJson = JSON.stringify({
            transmission: modalTransmissionCombo ? modalTransmissionCombo.value() : "Automatic",
            fuelType: modalFuelCombo ? modalFuelCombo.value() : "Petrol",
            seats: parseInt($("#txtSeats").val(), 10) || 5,
            luggageBags: parseInt($("#txtLuggageBags").val(), 10) || 3,
            mileageKmpl: parseFloat($("#txtSpecMileageKmpl").val()) || 18.0,
            horsepower: parseInt($("#txtHorsepower").val(), 10) || 110
        });

        var selectedFeatures = [];
        $(".chk-vehicle-feature:checked").each(function () {
            selectedFeatures.push($(this).val());
        });

        var serviceDateVal = modalServiceDatePicker && modalServiceDatePicker.value()
            ? kendo.toString(modalServiceDatePicker.value(), "yyyy-MM-dd")
            : kendo.toString(new Date(), "yyyy-MM-dd");

        var formData = new FormData();
        var vehicleId = parseInt($("#txtVehicleId").val(), 10) || 0;
        formData.append("CVehicleId", String(vehicleId));
        formData.append("CCategoryId", String(categoryIdVal));
        formData.append("CLocationId", String(locationIdVal));
        formData.append("CRegistrationNumber", $.trim($("#txtRegistrationNumber").val()).toUpperCase());
        formData.append("CBrand", $.trim($("#txtBrand").val()));
        formData.append("CModelName", $.trim($("#txtModelName").val()));
        formData.append("CManufactureYear", String(parseInt($("#txtManufactureYear").val(), 10) || 2024));
        formData.append("CColor", $.trim($("#txtColor").val()));
        formData.append("CStatus", modalStatusCombo ? modalStatusCombo.value() : "Available");
        formData.append("CMileageKm", String(parseInt($("#txtMileageKm").val(), 10) || 0));
        formData.append("CLastServiceMileageKm", String(parseInt($("#txtLastServiceMileageKm").val(), 10) || 0));
        formData.append("CLastServiceDate", serviceDateVal);
        formData.append("CFuelPercent", String(parseInt($("#txtFuelPercent").val(), 10) || 100));
        formData.append("CSpecs", specsJson);
        formData.append("CFeatures", JSON.stringify(selectedFeatures));

        var fileInput = document.getElementById("txtPrimaryImageFile");
        if (fileInput && fileInput.files && fileInput.files.length > 0) {
            formData.append("PrimaryImageFile", fileInput.files[0]);
        }

        $("#btnSaveVehicle").prop("disabled", true);
        $("#lblBtnSaveVehicle").text("Saving...");

        var currentToken = null;
        try {
            currentToken = sessionStorage.getItem("rn_access_token");
        } catch (err) {
        }

        var targetUrl = vehicleId > 0
            ? ApiClient.buildUrl("/api/vehicle/" + vehicleId)
            : ApiClient.buildUrl("/api/vehicle");

        $.ajax({
            url: targetUrl,
            type: vehicleId > 0 ? "PUT" : "POST",
            headers: currentToken ? { "Authorization": "Bearer " + currentToken } : {},
            data: formData,
            processData: false,
            contentType: false
        }).done(function (response) {
            $("#btnSaveVehicle").prop("disabled", false);
            $("#lblBtnSaveVehicle").text("Save vehicle");

            if (response && response.success) {
                if (vehicleWindow) {
                    vehicleWindow.close();
                }
                if (vehicleGrid) {
                    vehicleGrid.dataSource.read();
                }
                RideNowCommon.showToast(response.message || RideNowMessages.vehicleSavedSuccess, "success");
            } else {
                var msg = (response && response.message) ? response.message : RideNowMessages.validationSummaryError;
                $("#lblVehicleModalAlert").text(msg).removeClass("d-none");
            }
        }).fail(function (jqxhr) {
            $("#btnSaveVehicle").prop("disabled", false);
            $("#lblBtnSaveVehicle").text("Save vehicle");
            $("#lblVehicleModalAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function confirmDeleteVehicle(vehicleid) {
        if (!window.Swal) {
            return;
        }

        Swal.fire({
            title: "Retire this vehicle from active fleet?",
            text: "The vehicle status will be set to Retired and removed from active customer search results.",
            icon: "warning",
            showCancelButton: true,
            confirmButtonText: "Yes, retire vehicle",
            cancelButtonText: "Keep active"
        }).then(function (result) {
            if (result.isConfirmed) {
                ApiClient.del("/api/vehicle/" + vehicleid).done(function (res) {
                    if (res && res.success) {
                        if (vehicleGrid) {
                            vehicleGrid.dataSource.read();
                        }
                        RideNowCommon.showToast(res.message || RideNowMessages.vehicleDeletedSuccess, "success");
                    }
                }).fail(function (jqxhr) {
                    RideNowCommon.showToast(ApiClient.extractErrorMessage(jqxhr), "error");
                });
            }
        });
    }

    function bindEvents() {
        $("#btnOpenAddVehicle").on("click", function () {
            openAddModal();
        });

        $("#btnCancelVehicle").on("click", function () {
            if (vehicleWindow) {
                vehicleWindow.close();
            }
        });

        $("#btnSaveVehicle").on("click", function () {
            saveVehicle();
        });

        $("#btnApplyFilters, #btnRefreshGrid").on("click", function () {
            if (vehicleGrid) {
                vehicleGrid.dataSource.page(1);
            }
        });

        $("#txtFilterSearch").on("keypress", function (e) {
            if (e.which === 13) {
                e.preventDefault();
                if (vehicleGrid) {
                    vehicleGrid.dataSource.page(1);
                }
            }
        });

        $("#dgridVehicleList").on("click", ".btn-edit-vehicle", function () {
            var id = $(this).data("id");
            if (id) {
                openEditModal(id);
            }
        });

        $("#dgridVehicleList").on("click", ".btn-delete-vehicle", function () {
            var id = $(this).data("id");
            if (id) {
                confirmDeleteVehicle(id);
            }
        });
    }

    $(function () {
        initControls();
        initValidation();
        initGrid();
        bindEvents();
    });

    return {
        openAddModal: openAddModal,
        openEditModal: openEditModal
    };
})();