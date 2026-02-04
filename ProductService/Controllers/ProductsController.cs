using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.Models;

namespace ProductService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly ProductDbContext _context;
        private readonly ILogger<ProductsController> _logger;

        public ProductsController(
            ProductDbContext context,
            ILogger<ProductsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        //GET: api/products
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Product>>> Getproducts()
        {
            var products = await _context.Products.ToListAsync();
            return Ok(products);
        }

        //GET: api/products/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Product>> GetProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                _logger.LogWarning($"Product {id} not found");
                return NotFound(new { message = $"Product {id} not found" });
            }
                
            _logger.LogInformation($"Retrieved Product {id}");
            return Ok(product);    
        }

        // POST: api/products
        [HttpPost]
        public async Task<ActionResult<Product>> CreateProduct(CreateProductRequest request)
        {
            var product = new Product
            {
                Name = request.Name,
                Price = request.Price,
                Stock = request.Stock,
                CreatedAt = DateTime.Now
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();
            _logger.LogInformation($"Created Product {product.Id}");
            return CreatedAtAction(nameof(GetProduct), new { id = product.Id }, product);
        }


        // PUT: api/products/5/stock
        [HttpPut("{id}/stock")]
        public async Task<IActionResult> UpdateStock(int id, UpdateStockRequest request)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                _logger.LogWarning($"Product {id} not found for stock update");
                return NotFound(new { message = $"Product {id} not found" });
            }

            var oldStock = product.Stock;
            product.Stock += request.Quantity;
            if (product.Stock < 0)
            {
                _logger.LogWarning($"Insufficient stock for Product {id}. Current stock: {oldStock}, Requested change: {request.Quantity}");
                return BadRequest(new { message = "Insufficient stock" });
            }

            await _context.SaveChangesAsync();
            _logger.LogInformation($"Updated stock for Product {id}. Old Stock: {oldStock}, New Stock: {product.Stock}");
            return Ok(product);
        }

        // DELETE: api/products/5

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                _logger.LogWarning($"Product {id} not found for deletion");
                return NotFound(new { message = $"Product {id} not found" });
            }

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();
            _logger.LogInformation($"Deleted Product {id}");
            return NoContent();
        }
    }
}