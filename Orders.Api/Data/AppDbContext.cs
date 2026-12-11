
using Microsoft.EntityFrameworkCore;
using Orders.Api.Models;

namespace Orders.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<IdempotencyRecord> IdempotencyRecords
        => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(entity =>
        {
            entity.Property(p => p.Price).HasPrecision(18, 2);

            entity.ToTable(t =>
                t.HasCheckConstraint(
                    "CK_Products_Stock_NonNegative",
                    "\"Stock\" >= 0"));

            entity.ToTable(t =>
                t.HasCheckConstraint(
                    "CK_Products_Price_NonNegative",
                    "\"Price\" >= 0"));
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.Property(o => o.Total).HasPrecision(18, 2);

            entity.HasMany(o => o.Items)
                .WithOne(i => i.Order)
                .HasForeignKey(i => i.OrderId);

            entity.HasIndex(o => o.CreatedAt);
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.Property(i => i.UnitPrice).HasPrecision(18, 2);

            entity.ToTable(t =>
                t.HasCheckConstraint(
                    "CK_OrderItems_Quantity_Positive",
                    "\"Quantity\" > 0"));

            entity.ToTable(t =>
                t.HasCheckConstraint(
                    "CK_OrderItems_UnitPrice_NonNegative",
                    "\"UnitPrice\" >= 0"));
        });

        modelBuilder.Entity<IdempotencyRecord>(entity =>
        {
            entity.Property(i => i.Key)
                .HasMaxLength(200)
                .IsRequired();

            entity.HasIndex(i => i.Key)
                .IsUnique();

            entity.HasOne(i => i.Order)
                .WithOne()
                .HasForeignKey<IdempotencyRecord>(i => i.OrderId);
        });
    }
}
