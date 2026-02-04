using Microsoft.EntityFrameworkCore;
using ProductService.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Database
builder.Services.AddDbContext<ProductDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", builder =>
    {
        builder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

// Create database and seed data
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
    db.Database.EnsureCreated();
    
    // Seed sample products if empty
    if (!db.Products.Any())
    {
        db.Products.AddRange(
            new ProductService.Models.Product { Name = "Laptop Dell XPS 15", Price = 35000000, Stock = 20 },
            new ProductService.Models.Product { Name = "iPhone 15 Pro Max", Price = 30000000, Stock = 15 },
            new ProductService.Models.Product { Name = "Samsung Galaxy S24 Ultra", Price = 28000000, Stock = 10 }
        );
        db.SaveChanges();
        Console.WriteLine("✅ Sample products seeded");
    }
    
    Console.WriteLine("✅ ProductDb database created/verified");
}

Console.WriteLine("🚀 ProductService is running on http://localhost:5004");
Console.WriteLine("📖 Swagger: http://localhost:5004/swagger");

app.Run();