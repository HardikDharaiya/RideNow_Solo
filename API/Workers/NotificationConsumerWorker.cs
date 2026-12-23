using System;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using API.Services;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Workers
{
    public class NotificationConsumerWorker : BackgroundService
    {
        #region Variable Declaration

        private static readonly string[] ConsumedQueues = new[]
        {
            "booking.created",
            "booking.cancelled",
            "payment.completed",
            "maintenance.due",
            "fleet.alert",
            "security.alert"
        };

        private readonly object _channelAckLock = new object();
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<NotificationConsumerWorker> _logger;
        private IConnection? _connection;
        private IModel? _channel;

        #endregion

        #region Common

        public NotificationConsumerWorker(
            IServiceScopeFactory scopeFactory,
            IConfiguration configuration,
            ILogger<NotificationConsumerWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _configuration = configuration;
            _logger = logger;
        }

        #endregion

        #region Events

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);

            var rmqUserName = _configuration["RabbitMQ:UserName"] ?? string.Empty;
            var rmqPassword = _configuration["RabbitMQ:Password"] ?? string.Empty;

            if (string.IsNullOrWhiteSpace(rmqUserName) || string.IsNullOrWhiteSpace(rmqPassword))
            {
                _logger.LogWarning("RabbitMQ credentials are not configured in user-secrets; NotificationConsumerWorker paused.");
                return;
            }

            try
            {
                using (var scope = _scopeFactory.CreateScope())
                {
                    var mqRepo = scope.ServiceProvider.GetRequiredService<IMessageQueueRepository>();
                    mqRepo.EnsureTopologyDeclared();
                }

                var factory = new ConnectionFactory
                {
                    HostName = _configuration["RabbitMQ:HostName"] ?? "localhost",
                    Port = _configuration.GetValue<int>("RabbitMQ:Port", 5672),
                    UserName = rmqUserName,
                    Password = rmqPassword,
                    DispatchConsumersAsync = true,
                    ConsumerDispatchConcurrency = 4
                };

                _connection = factory.CreateConnection();
                _channel = _connection.CreateModel();
                _channel.BasicQos(0, 10, false);

                foreach (var queueName in ConsumedQueues)
                {
                    var currentQueue = queueName;
                    var consumer = new AsyncEventingBasicConsumer(_channel);
                    consumer.Received += async (sender, args) =>
                    {
                        await HandleMessageAsync(currentQueue, args);
                    };

                    _channel.BasicConsume(
                        queue: currentQueue,
                        autoAck: false,
                        consumer: consumer);
                }

                _logger.LogInformation("NotificationConsumerWorker subscribed to 6 RabbitMQ queues on ridenow.events.");

                while (!stoppingToken.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "NotificationConsumerWorker paused because RabbitMQ broker is unavailable.");
            }
        }

        public override void Dispose()
        {
            _channel?.Dispose();
            _connection?.Dispose();
            base.Dispose();
        }

        #endregion

        #region Functions

        private async Task HandleMessageAsync(string queueName, BasicDeliverEventArgs args)
        {
            if (_channel == null)
            {
                return;
            }

            try
            {
                var jsonPayload = Encoding.UTF8.GetString(args.Body.ToArray());
                var (notification, bookingId) = BuildNotificationFromPayload(queueName, jsonPayload);

                using var scope = _scopeFactory.CreateScope();
                var notificationRepository = scope.ServiceProvider.GetRequiredService<INotificationRepository>();
                await notificationRepository.CreateAsync(notification);

                await DispatchLiveEmailSafeAsync(scope.ServiceProvider, queueName, notification, bookingId);

                lock (_channelAckLock)
                {
                    _channel.BasicAck(args.DeliveryTag, false);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Routing message on queue {Queue} to dead-letter exchange ridenow.dlx.", queueName);
                lock (_channelAckLock)
                {
                    _channel.BasicNack(args.DeliveryTag, false, false);
                }
            }
        }

        private async Task DispatchLiveEmailSafeAsync(
            IServiceProvider serviceProvider,
            string queueName,
            Notification notification,
            int? bookingId)
        {
            try
            {
                var emailService = serviceProvider.GetService<IEmailService>();
                if (emailService == null)
                {
                    return;
                }

                if (queueName == "maintenance.due")
                {
                    var cacheRepo = serviceProvider.GetService<ICacheRepository>();
                    if (cacheRepo != null)
                    {
                        var dedupeKey = $"email:dedupe:maint:{notification.CTitle.ToLowerInvariant().Replace(" ", "_")}";
                        var alreadySent = await cacheRepo.GetAsync<string>(dedupeKey);
                        if (!string.IsNullOrWhiteSpace(alreadySent))
                        {
                            return;
                        }

                        await cacheRepo.SetAsync(dedupeKey, "1", TimeSpan.FromHours(24));
                    }
                }

                var userRepository = serviceProvider.GetService<IUserRepository>();
                var recipientEmail = await ResolveRecipientEmailAsync(userRepository, notification);
                if (string.IsNullOrWhiteSpace(recipientEmail))
                {
                    return;
                }

                byte[]? pdfBytes = null;
                string? pdfFileName = null;

                if (queueName == "payment.completed" && bookingId.HasValue && bookingId.Value > 0)
                {
                    var paymentRepository = serviceProvider.GetService<IPaymentRepository>();
                    var pdfService = serviceProvider.GetService<IPdfInvoiceService>();
                    if (paymentRepository != null && pdfService != null)
                    {
                        var receipt = await paymentRepository.GetReceiptByBookingIdAsync(bookingId.Value, null);
                        if (receipt != null)
                        {
                            pdfBytes = pdfService.GenerateGstInvoicePdf(receipt);
                            pdfFileName = pdfService.BuildInvoiceFileName(receipt);
                        }
                    }
                }

                var badgeLabel = ResolveEventBadgeLabel(queueName);
                var delivered = await emailService.SendNotificationEmailAsync(
                    recipientEmail,
                    notification.CTitle,
                    notification.CMessage,
                    badgeLabel,
                    pdfBytes,
                    pdfFileName);

                _logger.LogInformation(
                    "Notification email dispatch [{EventType}] -> Recipient={Recipient} | Delivered={Delivered} | PdfAttached={PdfAttached} | PdfFile={PdfFile}",
                    notification.CEventType,
                    recipientEmail,
                    delivered,
                    pdfBytes != null,
                    pdfFileName ?? "None");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Live email dispatch skipped for event {EventType}.", notification.CEventType);
            }
        }

        private async Task<string?> ResolveRecipientEmailAsync(
            IUserRepository? userRepository,
            Notification notification)
        {
            var smtpFallbackInbox = _configuration["Smtp:Username"]?.Trim();
            string? resolvedEmail = null;

            if (notification.CUserId.HasValue && userRepository != null)
            {
                var user = await userRepository.GetByIdAsync(notification.CUserId.Value);
                if (user != null && !string.IsNullOrWhiteSpace(user.CEmail))
                {
                    resolvedEmail = user.CEmail.Trim();
                }
            }

            if (string.IsNullOrWhiteSpace(resolvedEmail)
                || resolvedEmail.EndsWith("@ridenow.in", StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(smtpFallbackInbox) ? null : smtpFallbackInbox;
            }

            return resolvedEmail;
        }

        private static string ResolveEventBadgeLabel(string queueName)
        {
            return queueName switch
            {
                "booking.created" => "Booking Created",
                "booking.cancelled" => "Booking Cancelled",
                "payment.completed" => "GST Invoice & Payment Confirmed",
                "maintenance.due" => "Fleet Maintenance Alert",
                "fleet.alert" => "Live Telemetry Alert",
                _ => "Security Alert"
            };
        }

        private static (Notification Notification, int? BookingId) BuildNotificationFromPayload(string queueName, string jsonPayload)
        {
            using var doc = JsonDocument.Parse(jsonPayload);
            var root = doc.RootElement;

            int? userId = null;
            if (root.TryGetProperty("userId", out var uEl) && uEl.TryGetInt32(out var parsedUid))
            {
                userId = parsedUid;
            }

            int? bookingId = null;
            if (root.TryGetProperty("bookingId", out var bEl) && bEl.TryGetInt32(out var parsedBid))
            {
                bookingId = parsedBid;
            }

            if (queueName == "booking.created")
            {
                var bookingRef = ReadString(root, "bookingReference", "RN-NEW");
                return (new Notification
                {
                    CUserId = userId,
                    CTargetRole = "Customer",
                    CEventType = "booking.created",
                    CTitle = $"Reservation {bookingRef} created",
                    CMessage = $"Your vehicle reservation {bookingRef} was created successfully. Complete checkout within 10 minutes to lock your slot."
                }, bookingId);
            }

            if (queueName == "booking.cancelled")
            {
                var bookingRef = ReadString(root, "bookingReference", "RN-BOOKING");
                return (new Notification
                {
                    CUserId = userId,
                    CTargetRole = "Customer",
                    CEventType = "booking.cancelled",
                    CTitle = $"Reservation {bookingRef} cancelled",
                    CMessage = $"Your reservation {bookingRef} was cancelled and any applicable policy refund has been initiated."
                }, bookingId);
            }

            if (queueName == "payment.completed")
            {
                var invoiceNo = ReadString(root, "invoiceNumber", "INV-RN");
                var gateway = ReadString(root, "gateway", "UPI");
                return (new Notification
                {
                    CUserId = userId,
                    CTargetRole = "Customer",
                    CEventType = "payment.completed",
                    CTitle = $"GST Tax Invoice {invoiceNo} confirmed",
                    CMessage = $"Your payment via {gateway} was processed successfully. Your Rule 46 GST tax invoice {invoiceNo} is attached and ready to view."
                }, bookingId);
            }

            if (queueName == "maintenance.due")
            {
                var plate = ReadString(root, "registrationNumber", ReadString(root, "cRegistrationNumber", "Fleet Vehicle"));
                return (new Notification
                {
                    CUserId = null,
                    CTargetRole = "Admin",
                    CEventType = "maintenance.due",
                    CTitle = $"Maintenance alert for {plate}",
                    CMessage = $"Vehicle {plate} requires preventative workshop inspection or has an active scheduled service order."
                }, null);
            }

            if (queueName == "fleet.alert")
            {
                var plate = ReadString(root, "registrationNumber", "Fleet Vehicle");
                var alertDetail = ReadString(root, "alertMessage", "Telemetry threshold exceeded on Gujarat highway corridor.");
                return (new Notification
                {
                    CUserId = null,
                    CTargetRole = "Admin",
                    CEventType = "fleet.alert",
                    CTitle = $"Live Fleet Telemetry Alert: {plate}",
                    CMessage = alertDetail
                }, null);
            }

            var email = ReadString(root, "email", "Account");
            return (new Notification
            {
                CUserId = null,
                CTargetRole = "Admin",
                CEventType = "security.alert",
                CTitle = $"Security Lockout Alert: {email}",
                CMessage = $"Account {email} reached 5 unsuccessful sign-in attempts and was automatically locked for 15 minutes."
            }, null);
        }

        private static string ReadString(JsonElement root, string propName, string fallback)
        {
            if (root.TryGetProperty(propName, out var el) && el.ValueKind == JsonValueKind.String)
            {
                var val = el.GetString();
                if (!string.IsNullOrWhiteSpace(val))
                {
                    return val;
                }
            }

            return fallback;
        }

        #endregion
    }
}