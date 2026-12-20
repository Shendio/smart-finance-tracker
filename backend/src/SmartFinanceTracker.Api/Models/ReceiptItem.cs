namespace SmartFinanceTracker.Api.Models;

public class ReceiptItem
{
    public int Id { get; set; }

    public int ReceiptId { get; set; }
    public Receipt Receipt { get; set; } = null!;

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public string Name { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public decimal TotalPrice { get; set; }
}
