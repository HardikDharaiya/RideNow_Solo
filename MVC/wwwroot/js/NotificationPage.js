var NotificationPage = (function () {
    var filterCombo = null;
    var currentPage = 1;
    var pageSize = 10;
    var totalNotifications = 0;

    function initPage() {
        if (!RideNowCommon.enforceClientRoleGuard(null)) {
            return;
        }

        filterCombo = $("#cmbNotifFilter").kendoDropDownList({
            dataTextField: "text",
            dataValueField: "value",
            dataSource: [
                { text: "All notifications", value: "all" },
                { text: "Unread only", value: "unread" }
            ],
            value: "all",
            change: function () {
                currentPage = 1;
                loadNotifications();
            }
        }).data("kendoDropDownList");

        loadNotifications();
    }

    function getEventBadgeMeta(eventtype) {
        switch (eventtype) {
            case "payment.completed":
                return { label: "Payment Confirmed", badgeClass: "rn-badge-success", iconClass: "bi-receipt-cutoff" };
            case "booking.created":
                return { label: "Reservation Created", badgeClass: "rn-badge-primary", iconClass: "bi-calendar2-check" };
            case "booking.cancelled":
                return { label: "Reservation Cancelled", badgeClass: "rn-badge-warning", iconClass: "bi-calendar2-x" };
            case "maintenance.due":
                return { label: "Maintenance Alert", badgeClass: "rn-badge-warning", iconClass: "bi-tools" };
            case "fleet.alert":
                return { label: "Fleet Telemetry Alert", badgeClass: "rn-badge-danger", iconClass: "bi-geo-alt-fill" };
            case "security.alert":
                return { label: "Security Alert", badgeClass: "rn-badge-danger", iconClass: "bi-shield-exclamation" };
            default:
                return { label: eventtype || "System Notice", badgeClass: "rn-badge-accent", iconClass: "bi-bell" };
        }
    }

    function loadNotifications() {
        $("#lblNotificationAlert").addClass("d-none").text("");
        var filterVal = filterCombo ? filterCombo.value() : "all";
        var queryParams = {
            page: currentPage,
            pageSize: pageSize
        };

        if (filterVal === "unread") {
            queryParams.unreadOnly = true;
        }

        ApiClient.get("/api/notification", queryParams).done(function (res) {
            if (!res || !res.success || !res.data) {
                $("#lblNotificationEmpty").removeClass("d-none");
                return;
            }

            var items = Array.isArray(res.data.data) ? res.data.data : [];
            totalNotifications = typeof res.data.total === "number" ? res.data.total : items.length;
            renderNotifications(items);
            updatePager();
        }).fail(function (jqxhr) {
            $("#lblNotificationAlert").text(ApiClient.extractErrorMessage(jqxhr)).removeClass("d-none");
        });
    }

    function renderNotifications(items) {
        var container = $("#lstNotificationCards").empty();
        if (!items || items.length === 0) {
            $("#lblNotificationEmpty").removeClass("d-none");
            return;
        }

        $("#lblNotificationEmpty").addClass("d-none");

        for (var i = 0; i < items.length; i++) {
            var n = items[i];
            var meta = getEventBadgeMeta(n.cEventType);
            var isUnread = !n.cIsRead;

            var card = $('<article class="rn-card p-3 p-md-4"></article>');
            if (isUnread) {
                card.css("border-left", "4px solid var(--color-primary)");
            }

            var topBar = $('<div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2"></div>');
            var badgeGroup = $('<div class="d-flex flex-wrap align-items-center gap-2"></div>');

            var eventBadge = $('<span class="rn-badge ' + meta.badgeClass + '"></span>');
            eventBadge.append($('<i class="bi ' + meta.iconClass + '" aria-hidden="true"></i>'));
            eventBadge.append($("<span></span>").text(" " + meta.label));
            badgeGroup.append(eventBadge);

            if (isUnread) {
                badgeGroup.append($('<span class="rn-badge rn-badge-accent"></span>').text("New"));
            }

            var dateChip = $('<span class="small text-muted-ink"></span>').text(RideNowCommon.formatDateTimeDisplay(n.cCreatedAt));
            topBar.append(badgeGroup).append(dateChip);

            var bodyRow = $('<div class="row g-3 align-items-center"></div>');
            var textCol = $('<div class="col-12 col-md-9"></div>');
            textCol.append($('<h2 class="h5 mb-1"></h2>').text(n.cTitle || "Notification"));
            textCol.append($('<p class="small text-muted-ink mb-0"></p>').text(n.cMessage || ""));

            var actionCol = $('<div class="col-12 col-md-3 d-flex justify-content-md-end"></div>');
            if (isUnread) {
                var btnRead = $('<button type="button" class="btn-rn-outline px-3 py-1 small btn-mark-notif-read"></button>')
                    .attr("data-id", String(n.cNotificationId))
                    .text("Mark as read");
                actionCol.append(btnRead);
            } else {
                actionCol.append($('<span class="rn-spec-chip"></span>').text("Read"));
            }

            bodyRow.append(textCol).append(actionCol);
            card.append(topBar).append(bodyRow);
            container.append(card);
        }
    }

    function updatePager() {
        var totalPages = Math.max(1, Math.ceil(totalNotifications / pageSize));
        $("#lblNotifPageInfo").text("Page " + currentPage + " of " + totalPages + " (" + totalNotifications + " notifications)");
        $("#btnPrevNotif").prop("disabled", currentPage <= 1);
        $("#btnNextNotif").prop("disabled", currentPage >= totalPages);
    }

    function markSingleRead(notificationid) {
        ApiClient.put("/api/notification/" + notificationid + "/read", {}).done(function (res) {
            if (res && res.success) {
                RideNowCommon.showToast(res.message || "Notification marked as read.", "success");
                RideNowCommon.pollUnreadNotifications();
                loadNotifications();
            }
        }).fail(function (jqxhr) {
            RideNowCommon.showToast(ApiClient.extractErrorMessage(jqxhr), "error");
        });
    }

    function markAllRead() {
        ApiClient.put("/api/notification/read-all", {}).done(function (res) {
            if (res && res.success) {
                RideNowCommon.showToast(res.message || "All notifications marked as read.", "success");
                RideNowCommon.pollUnreadNotifications();
                loadNotifications();
            }
        }).fail(function (jqxhr) {
            RideNowCommon.showToast(ApiClient.extractErrorMessage(jqxhr), "error");
        });
    }

    function bindEvents() {
        $("#btnRefreshNotifications").on("click", function () {
            loadNotifications();
        });

        $("#btnMarkAllRead").on("click", function () {
            markAllRead();
        });

        $("#lstNotificationCards").on("click", ".btn-mark-notif-read", function () {
            var id = parseInt($(this).attr("data-id"), 10);
            if (id) {
                markSingleRead(id);
            }
        });

        $("#btnPrevNotif").on("click", function () {
            if (currentPage > 1) {
                currentPage--;
                loadNotifications();
            }
        });

        $("#btnNextNotif").on("click", function () {
            currentPage++;
            loadNotifications();
        });
    }

    $(function () {
        initPage();
        bindEvents();
    });

    return {
        loadNotifications: loadNotifications
    };
})();