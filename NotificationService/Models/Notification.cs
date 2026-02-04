namespace NotificationService.Models
{
    public class Notification
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string Message { get; set; } = string.Empty;
        public string Type { get; set; } = "OrderCompleted"; // OrderCompleted, OrderFailed, etc.
        public bool IsRead { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}