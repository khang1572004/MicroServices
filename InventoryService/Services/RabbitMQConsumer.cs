using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;
using Shared.RabbitMQ;
using Shared.Events;
using InventoryService.Data;
using InventoryService.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Services
{
    public class RabbitMQConsumer : BackgroundService
    {
        private readonly ILogger<RabbitMQConsumer> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly RabbitMQSettings _settings;
        private readonly IHttpClientFactory _httpClientFactory;
        private IConnection? _connection;
        private IModel? _channel;

        public RabbitMQConsumer(
            IOptions<RabbitMQSettings> settings,
            ILogger<RabbitMQConsumer> logger,
            IServiceScopeFactory scopeFactory,
            IHttpClientFactory httpClientFactory)
        {
            _settings = settings.Value;
            _logger = logger;
            _scopeFactory = scopeFactory;
            _httpClientFactory = httpClientFactory;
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
                    queue: QueueNames.OrderCreated,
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
                        var orderCreatedEvent = JsonSerializer.Deserialize<OrderCreatedEvent>(message);

                        if (orderCreatedEvent != null)
                        {
                            _logger.LogInformation($"📨 Received OrderCreatedEvent for Order {orderCreatedEvent.OrderId}");
                            await ProcessOrderCreatedEvent(orderCreatedEvent);
                        }

                        _channel.BasicAck(deliveryTag: ea.DeliveryTag, multiple: false);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "❌ Error processing message");
                        _channel.BasicNack(deliveryTag: ea.DeliveryTag, multiple: false, requeue: true);
                    }
                };

                _channel.BasicConsume(queue: QueueNames.OrderCreated, autoAck: false, consumer: consumer);
                _logger.LogInformation($"✅ RabbitMQ Consumer listening on queue: {QueueNames.OrderCreated}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Failed to start RabbitMQ Consumer");
            }

            return Task.CompletedTask;
        }

        private async Task ProcessOrderCreatedEvent(OrderCreatedEvent orderEvent)
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var publisher = scope.ServiceProvider.GetRequiredService<RabbitMQPublisher>();

            try
            {
                // 1. Call ProductService via HttpClient to get product info
                var httpClient = _httpClientFactory.CreateClient("ProductService");
                _logger.LogInformation($"🌐 Calling ProductService for Product {orderEvent.ProductId}");
                
                var response = await httpClient.GetAsync($"/api/products/{orderEvent.ProductId}");
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError($"❌ ProductService returned {response.StatusCode} for Product {orderEvent.ProductId}");
                    return;
                }

                var productJson = await response.Content.ReadAsStringAsync();
                var product = JsonSerializer.Deserialize<ProductDto>(productJson, new JsonSerializerOptions 
                { 
                    PropertyNameCaseInsensitive = true 
                });

                if (product == null)
                {
                    _logger.LogError($"❌ Product {orderEvent.ProductId} not found");
                    return;
                }

                _logger.LogInformation($"✅ Product info received: {product.Name}, Price: {product.Price:N0} VND");

                // 2. Check stock
                if (product.Stock < orderEvent.Quantity)
                {
                    _logger.LogWarning($"❌ Insufficient stock. Available: {product.Stock}, Requested: {orderEvent.Quantity}");
                    return;
                }

                // 3. Create inventory item
                var inventoryItem = new InventoryItem
                {
                    OrderId = orderEvent.OrderId,
                    ProductId = orderEvent.ProductId,
                    ProductName = product.Name,
                    Quantity = orderEvent.Quantity,
                    TotalAmount = product.Price * orderEvent.Quantity,
                    CustomerName = orderEvent.CustomerName,
                    Status = "Completed",
                    CreatedAt = DateTime.Now
                };

                dbContext.InventoryItems.Add(inventoryItem);
                await dbContext.SaveChangesAsync();

                _logger.LogInformation($"✅ Inventory item created for Order {orderEvent.OrderId}");

                // 4. Update product stock (call ProductService)
                var updateStockPayload = new { quantity = -orderEvent.Quantity };
                var updateContent = new StringContent(
                    JsonSerializer.Serialize(updateStockPayload),
                    Encoding.UTF8,
                    "application/json");

                var updateResponse = await httpClient.PutAsync(
                    $"/api/products/{orderEvent.ProductId}/stock",
                    updateContent);

                if (updateResponse.IsSuccessStatusCode)
                {
                    _logger.LogInformation($"📦 Product stock updated successfully");
                }

                // 5. Publish OrderCompletedEvent
                var orderCompletedEvent = new OrderCompletedEvent
                {
                    OrderId = orderEvent.OrderId,
                    ProductId = orderEvent.ProductId,
                    ProductName = product.Name,
                    Quantity = orderEvent.Quantity,
                    CustomerName = orderEvent.CustomerName,
                    TotalAmount = inventoryItem.TotalAmount,
                    CompletedAt = DateTime.Now
                };

                publisher.PublishOrderCompleted(orderCompletedEvent);
                _logger.LogInformation($"📨 OrderCompletedEvent published for Order {orderEvent.OrderId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Error processing Order {orderEvent.OrderId}");
            }
        }

        public override void Dispose()
        {
            _channel?.Close();
            _connection?.Close();
            base.Dispose();
        }

        // DTO for ProductService response
        private class ProductDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
            public decimal Price { get; set; }
            public int Stock { get; set; }
        }
    }
}