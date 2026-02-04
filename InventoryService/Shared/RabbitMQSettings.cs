namespace Shared.RabbitMQ
{
    public class RabbitMQSettings
    {
        public string HostName { get; set; } = "localhost";
        public int Port { get; set; } = 5672;
        public string UserName { get; set; } = "guest";
        public string Password { get; set; } = "guest";
        public string VirtualHost { get; set; } = "/";
    }

    public static class QueueNames
    {
        public const string OrderCreated = "order.created";
        public const string OrderCompleted = "order.completed";
    }
}