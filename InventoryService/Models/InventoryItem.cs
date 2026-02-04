namespace InventoryService.Models
{
    public class InventoryItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal TotalAmount { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Status { get; set; } = "Reserved"; // Reserved, Completed
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}