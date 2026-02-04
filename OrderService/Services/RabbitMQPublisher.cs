using RabbitMQ.Client;
using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;
using Shared.RabbitMQ;

namespace OrderService.Services
{
    public class RabbitMQPublisher : IDisposable
    {
        private readonly IConnection _connection;
        private readonly IModel _channel;
        private readonly ILogger<RabbitMQPublisher> _logger;

        public RabbitMQPublisher(IOptions<RabbitMQSettings> settings, ILogger<RabbitMQPublisher> logger)
        {
            _logger = logger;
            
            try
            {
                var factory = new ConnectionFactory
                {
                    HostName = settings.Value.HostName,
                    Port = settings.Value.Port,
                    UserName = settings.Value.UserName,
                    Password = settings.Value.Password,
                    VirtualHost = settings.Value.VirtualHost
                };

                _connection = factory.CreateConnection();
                _channel = _connection.CreateModel();

                // Declare queues
                _channel.QueueDeclare(
                    queue: QueueNames.OrderCreated, 
                    durable: true, 
                    exclusive: false, 
                    autoDelete: false, 
                    arguments: null);
                
                _logger.LogInformation("✅ RabbitMQ Publisher connected successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Failed to connect to RabbitMQ");
                throw;
            }
        }

        public void PublishOrderCreated<T>(T message)
        {
            try
            {
                var json = JsonSerializer.Serialize(message);
                var body = Encoding.UTF8.GetBytes(json);

                var properties = _channel.CreateBasicProperties();
                properties.Persistent = true;

                _channel.BasicPublish(
                    exchange: "",
                    routingKey: QueueNames.OrderCreated,
                    basicProperties: properties,
                    body: body);

                _logger.LogInformation($"📤 Published to {QueueNames.OrderCreated}: {json}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Failed to publish message");
                throw;
            }
        }

        public void Dispose()
        {
            _channel?.Close();
            _connection?.Close();
            _logger.LogInformation("🔌 RabbitMQ Publisher connection closed");
        }
    }
}