using Microsoft.EntityFrameworkCore;
using SmartFinanceTracker.Api.Models;

namespace SmartFinanceTracker.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<ReceiptItem> ReceiptItems => Set<ReceiptItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Category>(entity =>
        {
            entity.Property(c => c.Name).HasMaxLength(100).IsRequired();
            entity.HasIndex(c => c.Name).IsUnique();
            entity.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);
            entity.Property(c => c.MonthlyBudgetLimit).HasPrecision(18, 2);

            entity.HasData(
                new Category { Id = 1, Name = "Jedzenie", Type = TransactionType.Expense },
                new Category { Id = 2, Name = "Chemia", Type = TransactionType.Expense },
                new Category { Id = 3, Name = "Transport", Type = TransactionType.Expense },
                new Category { Id = 4, Name = "Rozrywka", Type = TransactionType.Expense },
                new Category { Id = 5, Name = "Zdrowie", Type = TransactionType.Expense },
                new Category { Id = 6, Name = "Ubrania", Type = TransactionType.Expense },
                new Category { Id = 7, Name = "Inne", Type = TransactionType.Expense },
                new Category { Id = 8, Name = "Wynagrodzenie", Type = TransactionType.Income }
            );
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.Property(t => t.Amount).HasPrecision(18, 2);
            entity.Property(t => t.Type).HasConversion<string>().HasMaxLength(20);
            entity.Property(t => t.Description).HasMaxLength(250);

            entity.HasOne(t => t.Category)
                .WithMany(c => c.Transactions)
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Receipt)
                .WithMany(r => r.Transactions)
                .HasForeignKey(t => t.ReceiptId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Receipt>(entity =>
        {
            entity.Property(r => r.OriginalFileName).HasMaxLength(255).IsRequired();
            entity.Property(r => r.StoragePath).HasMaxLength(500).IsRequired();
            entity.Property(r => r.ContentType).HasMaxLength(100).IsRequired();
            entity.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(r => r.ShopName).HasMaxLength(150);
            entity.Property(r => r.TotalAmount).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ReceiptItem>(entity =>
        {
            entity.Property(i => i.Name).HasMaxLength(200).IsRequired();
            entity.Property(i => i.Quantity).HasPrecision(18, 3);
            entity.Property(i => i.TotalPrice).HasPrecision(18, 2);

            entity.HasOne(i => i.Receipt)
                .WithMany(r => r.Items)
                .HasForeignKey(i => i.ReceiptId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Category)
                .WithMany(c => c.ReceiptItems)
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
