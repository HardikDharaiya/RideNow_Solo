var ManageBookingPage = (function () {
    var bookingsGrid = null;
    var statusCombo = null;
    var hubCombo = null;

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard("Admin")) {
            return;
        }

        statusCombo = $("#cmbAdminBookingStatus").kendoDropDownList({
            optionLabel: "All statuses",
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "Pending", value: "Pending" },
                { text: "Confirmed", value: "Confirmed" },
                { text: "Active", value: "Active" },
                { text: "Completed", value: "Completed" },
                { text: "Cancelled", value: "Cancelled" }
            ]
        }).data("kendoDropDownList");

        hubCombo = $("#cmbAdminPickupHub").kendoDropDownList({
            optionLabel: "All Gujarat hubs",
            dataTextField: "cLocationName",
            dataValueField: "cLocationId",
            dataSource: []
        }).data("kendoDropDownList");

        ApiClient.get("/api/location").done(function (res) {
            if (res && res.success && Array.isArray(res.data) && hubCombo) {
                hubCombo.dataSource.data(res.data);
            }
        });

        initGrid();
    }

    function initGrid() {
        bookingsGrid = $("#dgridBookings").kendoGrid({
            dataSource: {
                transport: {
                    read: function (options) {
                        var q = {
                            page: options.data.page || 1,
                            pageSize: options.data.pageSize || 10,
                            search: $.trim($("#txtBookingSearch").val()) || null,
                            status: statusCombo && statusCombo.value() ? statusCombo.value() : null,
                            locationId: hubCombo && hubCombo.value() ? parseInt(hubCombo.value(), 10) : null
                        };

                        if (options.data.sort && options.data.sort.length > 0) {
                            q.sortField = options.data.sort[0].field;
                            q.sortDir = options.data.sort[0].dir;
                        }

                        ApiClient.get("/api/booking/all", q).done(function (res) {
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
                    model: { id: "cBookingId" }
                },
                pageSize: 10,
                serverPaging: true,
                serverSorting: true
            },
            pageable: {
                refresh: true,
                pageSizes: [10, 20, 50],
                buttonCount: 5
            },
            sortable: true,
            scrollable: false,
            columns: [
                {
                    field: "cBookingReference",
                    title: "Reference",
                    width: 165,
                    template: '<div class="fw-bold font-monospace small">#: cBookingReference #</div><div class="small text-muted-ink">#: cRentalType #</div>'
                },
                {
                    field: "customerName",
                    title: "Customer",
                    media: "(min-width: 768px)",
                    template: '<div class="fw-bold">#: customerName #</div><div class="small text-muted-ink">#: customerMobile #</div>'
                },
                {
                    field: "registrationNumber",
                    title: "Vehicle & Plate",
                    template: '<div class="fw-bold">#: vehicleBrand # #: vehicleModelName #</div><div class="small font-monospace text-muted-ink">#: registrationNumber # &bull; #: categoryName #</div>'
                },
                {
                    field: "cPickupTimestamp",
                    title: "Pickup & Return",
                    media: "(min-width: 992px)",
                    template: function (d) {
                        var pStr = kendo.htmlEncode(RideNowCommon.formatDateTimeDisplay(d.cPickupTimestamp));
                        var rStr = kendo.htmlEncode(RideNowCommon.formatDateTimeDisplay(d.cReturnTimestamp));
                        return '<div class="small"><strong>Out:</strong> ' + pStr + '</div><div class="small"><strong>In:</strong> ' + rStr + "</div>";
                    }
                },
                {
                    field: "cTotalAmount",
                    title: "Total (INR)",
                    width: 130,
                    media: "(min-width: 768px)",
                    template: function (d) {
                        return '<span class="fw-bold">' + kendo.htmlEncode(RideNowCommon.formatInr(d.cTotalAmount)) + "</span>";
                    }
                },
                {
                    field: "cStatus",
                    title: "Status",
                    width: 120,
                    template: function (d) {
                        var st = d.cStatus || "Pending";
                        var cls = "rn-badge-primary";
                        if (st === "Confirmed" || st === "Completed") {
                            cls = "rn-badge-success";
                        } else if (st === "Pending") {
                            cls = "rn-badge-warning";
                        } else if (st === "Cancelled") {
                            cls = "rn-badge-danger";
                        }
                        return '<span class="rn-badge ' + cls + '">' + kendo.htmlEncode(st) + "</span>";
                    }
                },
                {
                    title: "Transition",
                    width: 185,
                    sortable: false,
                    template: function (d) {
                        var st = d.cStatus || "";
                        var id = d.cBookingId;
                        var buttons = '<a href="/Booking/Receipt/' + id + '" class="btn-rn-outline px-2 py-1 small" title="View GST Receipt"><i class="bi bi-receipt" aria-hidden="true"></i></a>';
                        if (st === "Confirmed") {
                            buttons += ' <button type="button" class="btn-rn-primary px-2 py-1 small btn-admin-status" data-id="' + id + '" data-next="Active">Dispatch</button>';
                        } else if (st === "Active") {
                            buttons += ' <button type="button" class="btn-rn-accent px-2 py-1 small btn-admin-status" data-id="' + id + '" data-next="Completed">Complete</button>';
                        }
                        return '<div class="d-flex gap-1">' + buttons + "</div>";
                    }
                }
            ]
        }).data("kendoGrid");
    }

    function updateBookingStatus(bookingid, nextstatus) {
        ApiClient.put("/api/booking/" + bookingid + "/status?status=" + encodeURIComponent(nextstatus), {}).done(function (res) {
            if (res && res.success) {
                RideNowCommon.showToast("Reservation status updated to " + nextstatus + ".", "success");
                if (bookingsGrid) {
                    bookingsGrid.dataSource.read();
                }
            }
        }).fail(function (jqxhr) {
            RideNowCommon.showToast(ApiClient.extractErrorMessage(jqxhr), "error");
        });
    }

    function bindEvents() {
        $("#btnFilterAdminBookings, #btnRefreshBookings").on("click", function () {
            if (bookingsGrid) {
                bookingsGrid.dataSource.page(1);
            }
        });

        $("#txtBookingSearch").on("keypress", function (e) {
            if (e.which === 13) {
                e.preventDefault();
                if (bookingsGrid) {
                    bookingsGrid.dataSource.page(1);
                }
            }
        });

        $("#dgridBookings").on("click", ".btn-admin-status", function () {
            var id = $(this).data("id");
            var next = $(this).data("next");
            if (id && next) {
                updateBookingStatus(id, next);
            }
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        updateBookingStatus: updateBookingStatus
    };
})();