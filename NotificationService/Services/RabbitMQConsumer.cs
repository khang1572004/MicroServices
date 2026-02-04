using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;
using Shared.RabbitMQ;
using Shared.Events;
using NotificationService.Data;
using NotificationService.Models;

namespace NotificationService.Services
{
    public class RabbitMQConsumer : BackgroundService
    {
        private readonly ILogger<RabbitMQConsumer> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly RabbitMQSettings _settings;
        private IConnection? _connection;
        private IModel? _channel;

        public RabbitMQConsumer(
            IOptions<RabbitMQSettings> settings,
            ILogger<RabbitMQConsumer> logger,
            IServiceScopeFactory scopeFactory)
        {
            _settings = settings.Value;
            _logger = logger;
            _scopeFactory = scopeFactory;
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                var factory = new ConnectionFactory
                {
                    HostName = _settings.HostName,
                    Port = _settings.Port,
                    UserName = _settings.UserName,
                    Password = _settings.Password,
                    VirtualHost = _settings.VirtualHost,
                    DispatchConsumersAsync = true
                };

                _connection = factory.CreateConnection();
                _channel = _connection.CreateModel();

                _channel.QueueDeclare(
                    queue: QueueNames.OrderCompleted,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null);

                _channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

                var consumer = new AsyncEventingBasicConsumer(_channel);
                consumer.Received += async (model, ea) =>
                {
                    try
                    {
                        var body = ea.Body.ToArray();
                        var message = Encoding.UTF8.GetString(body);
                        var orderCompletedEvent = JsonSerializer.Deserialize<OrderCompletedEvent>(message);

                        if (orderCompletedEvent != null)
                        {
                            _logger.LogInformation($"📨 Received OrderCompletedEvent for Order {orderCompletedEvent.OrderId}");
                            await ProcessOrderCompletedEvent(orderCompletedEvent);
                        }

                        _channel.BasicAck(deliveryTag: ea.DeliveryTag, multiple: false);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "❌ Error processing message");
                        _channel.BasicNack(deliveryTag: ea.DeliveryTag, multiple: false, requeue: true);
                    }
                };

                _channel.BasicConsume(queue: QueueNames.OrderCompleted, autoAck: false, consumer: consumer);
                _logger.LogInformation($"✅ RabbitMQ Consumer listening on queue: {QueueNames.OrderCompleted}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Failed to start RabbitMQ Consumer");
            }

            return Task.CompletedTask;
        }

        private async Task ProcessOrderCompletedEvent(OrderCompletedEvent orderEvent)
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();

            try
            {
                var notification = new Notification
                {
                    OrderId = orderEvent.OrderId,
                    Message = $"Order #{orderEvent.OrderId} completed! Customer: {orderEvent.CustomerName}, " +
                             $"Product: {orderEvent.ProductName}, Quantity: {orderEvent.Quantity}, " +
                             $"Total: {orderEvent.TotalAmount:N0} VND",
                    Type = "OrderCompleted",
                    IsRead = false,
                    CreatedAt = DateTime.Now
                };

                dbContext.Notifications.Add(notification);
                await dbContext.SaveChangesAsync();

                _logger.LogInformation($"✅ Notification created for Order {orderEvent.OrderId}");
                _logger.LogInformation($"📧 {notification.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error creating notification for Order {orderEvent.OrderId}");
            }
        }

        public override void Dispose()
        {
            _channel?.Close();
            _connection?.Close();
            base.Dispose();
        }
    }
}