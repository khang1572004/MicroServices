using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.Models;
using OrderService.Services;
using Shared.Events;

namespace OrderService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OrdersController : ControllerBase
    {
        private readonly OrderDbContext _context;
        private readonly RabbitMQPublisher _publisher;
        private readonly ILogger<OrdersController> _logger;

        public OrdersController(
            OrderDbContext context,
            RabbitMQPublisher publisher,
            ILogger<OrdersController> logger)
        {
            _context = context;
            _publisher = publisher;
            _logger = logger;
        }

        // GET: api/orders
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Order>>> GetOrders()
        {
            var orders = await _context.Orders.OrderByDescending(o => o.CreatedAt).ToListAsync();
            return Ok(orders);
        }

        // GET: api/orders/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Order>> GetOrder(int id)
        {
            var order = await _context.Orders.FindAsync(id);
            if (order == null)
                return NotFound(new { message = $"Order {id} not found" });

            return Ok(order);
        }

        // POST: api/orders
        [HttpPost]
        public async Task<ActionResult<Order>> CreateOrder(CreateOrderRequest request)
        {
            _logger.LogInformation($"📝 Creating order for Product {request.ProductId}, Qty: {request.Quantity}");

            var order = new Order
            {
                ProductId = request.ProductId,
                Quantity = request.Quantity,
                CustomerName = request.CustomerName,
                Status = "Pending",
                CreatedAt = DateTime.Now
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            _logger.LogInformation($"✅ Order {order.Id} created successfully");

            // Publish event to RabbitMQ
            try
            {
                var orderCreatedEvent = new OrderCreatedEvent
                {
                    OrderId = order.Id,
                    ProductId = order.ProductId,
                    Quantity = order.Quantity,
                    CustomerName = order.CustomerName,
                    CreatedAt = order.CreatedAt
                };

                _publisher.PublishOrderCreated(orderCreatedEvent);
                _logger.LogInformation($"📨 OrderCreatedEvent published for Order {order.Id}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Failed to publish event for Order {order.Id}");
            }

            return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, order);
        }

        // GET: api/orders/stats
        [HttpGet("stats")]
        public async Task<ActionResult<object>> GetStats()
        {
            var total = await _context.Orders.CountAsync();
            var pending = await _context.Orders.CountAsync(o => o.Status == "Pending");
            var processing = await _context.Orders.CountAsync(o => o.Status == "Processing");
            var completed = await _context.Orders.CountAsync(o => o.Status == "Completed");

            return Ok(new
            {
                totalOrders = total,
                pendingOrders = pending,
                processingOrders = processing,
                completedOrders = completed
            });
        }
    }
}