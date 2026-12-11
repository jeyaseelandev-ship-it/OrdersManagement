
using Microsoft.EntityFrameworkCore;
using Orders.Api.Data;
using Orders.Api.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

var dbPath = Path.Combine(
    builder.Environment.ContentRootPath,
    "orders.db"
);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath};Default Timeout=30")
);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Enable Swagger
app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

// Create database and add sample products
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    db.Database.EnsureCreated();

    if (!db.Products.Any())
    {
        db.Products.AddRange(
            new Product
            {
                Name = "Laptop",
                Price = 50000,
                Stock = 5
            },
            new Product
            {
                Name = "Mouse",
                Price = 500,
                Stock = 10
            },
            new Product
            {
                Name = "Keyboard",
                Price = 1500,
                Stock = 3
            }
        );

        db.SaveChanges();
    }
}

app.Run();

public partial class Program { }
