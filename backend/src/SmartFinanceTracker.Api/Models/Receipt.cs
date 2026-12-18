namespace SmartFinanceTracker.Api.Models;

public class Receipt
{
    public int Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.UtcNow;

    public ReceiptStatus Status { get; set; } = ReceiptStatus.Pending;

    public string? ShopName { get; set; }
    public DateOnly? ReceiptDate { get; set; }
    public decimal? TotalAmount { get; set; }

    public ICollection<ReceiptItem> Items { get; set; } = [];
    public ICollection<Transaction> Transactions { get; set; } = [];
}
