using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using InventoryService.Data;
using InventoryService.Models;

namespace InventoryService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class InventoryController : ControllerBase
    {
        private readonly InventoryDbContext _context;
        private readonly ILogger<InventoryController> _logger;

        public InventoryController(InventoryDbContext context, ILogger<InventoryController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: api/inventory
        [HttpGet]
        public async Task<ActionResult<IEnumerable<InventoryItem>>> GetInventoryItems()
        {
            var items = await _context.InventoryItems
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();
            
            return Ok(items);
        }

        // GET: api/inventory/5
        [HttpGet("{id}")]
        public async Task<ActionResult<InventoryItem>> GetInventoryItem(int id)
        {
            var item = await _context.InventoryItems.FindAsync(id);
            if (item == null)
                return NotFound();

            return Ok(item);
        }

        // GET: api/inventory/order/5
        [HttpGet("order/{orderId}")]
        public async Task<ActionResult<InventoryItem>> GetByOrderId(int orderId)
        {
            var item = await _context.InventoryItems
                .FirstOrDefaultAsync(i => i.OrderId == orderId);
            
            if (item == null)
                return NotFound(new { message = $"No inventory item found for Order {orderId}" });

            return Ok(item);
        }

        // GET: api/inventory/stats
        [HttpGet("stats")]
        public async Task<ActionResult<object>> GetStats()
        {
            var total = await _context.InventoryItems.CountAsync();
            var totalAmount = await _context.InventoryItems.SumAsync(i => i.TotalAmount);
            var totalQuantity = await _context.InventoryItems.SumAsync(i => i.Quantity);

            return Ok(new
            {
                totalItems = total,
                totalRevenue = totalAmount,
                totalQuantitySold = totalQuantity
            });
        }
    }
}