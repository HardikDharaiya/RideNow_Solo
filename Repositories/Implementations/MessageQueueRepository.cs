using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Repositories.Interfaces;

namespace Repositories.Implementations
{
    public class MessageQueueRepository : IMessageQueueRepository
    {
        #region Variable Declaration

        private static readonly string[] EventQueues = new[]
        {
            "booking.created",
            "booking.cancelled",
            "payment.completed",
            "maintenance.due",
            "fleet.alert",
            "security.alert"
        };

        private readonly string _hostName;
        private readonly int _port;
        private readonly string _userName;
        private readonly string _password;
        private readonly string _exchangeName;
        private readonly string _deadLetterExchangeName;
        private readonly ILogger<MessageQueueRepository> _logger;

        #endregion

        #region Common

        public MessageQueueRepository(
            IConfiguration configuration,
            ILogger<MessageQueueRepository> logger)
        {
            _hostName = configuration["RabbitMQ:HostName"] ?? "localhost";
            _port = configuration.GetValue<int>("RabbitMQ:Port", 5672);
            _userName = configuration["RabbitMQ:UserName"] ?? string.Empty;
            _password = configuration["RabbitMQ:Password"] ?? string.Empty;
            _exchangeName = configuration["RabbitMQ:ExchangeName"] ?? "ridenow.events";
            _deadLetterExchangeName = configuration["RabbitMQ:DeadLetterExchangeName"] ?? "ridenow.dlx";
            _logger = logger;
        }

        #endregion

        #region Functions

        public void EnsureTopologyDeclared()
        {
            if (string.IsNullOrWhiteSpace(_userName) || string.IsNullOrWhiteSpace(_password))
            {
                _logger.LogWarning("RabbitMQ credentials are not configured in user-secrets; skipping topology declaration.");
                return;
            }

            try
            {
                var factory = BuildConnectionFactory();
                using var connection = factory.CreateConnection();
                using var channel = connection.CreateModel();

                channel.ExchangeDeclare(
                    exchange: _deadLetterExchangeName,
                    type: ExchangeType.Direct,
                    durable: true,
                    autoDelete: false,
                    arguments: null);

                channel.QueueDeclare(
                    queue: "ridenow.dlq",
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null);

                channel.QueueBind(
                    queue: "ridenow.dlq",
                    exchange: _deadLetterExchangeName,
                    routingKey: "ridenow.dead");

                channel.ExchangeDeclare(
                    exchange: _exchangeName,
                    type: ExchangeType.Topic,
                    durable: true,
                    autoDelete: false,
                    arguments: null);

                var queueArgs = new Dictionary<string, object>
                {
                    ["x-dead-letter-exchange"] = _deadLetterExchangeName,
                    ["x-dead-letter-routing-key"] = "ridenow.dead"
                };

                foreach (var queueName in EventQueues)
                {
                    channel.QueueDeclare(
                        queue: queueName,
                        durable: true,
                        exclusive: false,
                        autoDelete: false,
                        arguments: queueArgs);

                    channel.QueueBind(
                        queue: queueName,
                        exchange: _exchangeName,
                        routingKey: queueName);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "RabbitMQ topology declaration skipped because broker is temporarily unreachable.");
            }
        }

        public Task PublishEventAsync(string routingKey, object payload)
        {
            if (string.IsNullOrWhiteSpace(_userName) || string.IsNullOrWhiteSpace(_password))
            {
                _logger.LogWarning("RabbitMQ credentials are not configured in user-secrets; skipped PublishEventAsync for {RoutingKey}.", routingKey);
                return Task.CompletedTask;
            }

            try
            {
                var factory = BuildConnectionFactory();
                using var connection = factory.CreateConnection();
                using var channel = connection.CreateModel();

                var json = JsonSerializer.Serialize(payload);
                var body = Encoding.UTF8.GetBytes(json);

                var props = channel.CreateBasicProperties();
                props.Persistent = true;
                props.ContentType = "application/json";
                props.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

                channel.BasicPublish(
                    exchange: _exchangeName,
                    routingKey: routingKey,
                    basicProperties: props,
                    body: body);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "RabbitMQ PublishEventAsync skipped for routing key {RoutingKey}.", routingKey);
            }

            return Task.CompletedTask;
        }

        private ConnectionFactory BuildConnectionFactory()
        {
            return new ConnectionFactory
            {
                HostName = _hostName,
                Port = _port,
                UserName = _userName,
                Password = _password,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(3)
            };
        }

        #endregion
    }
}