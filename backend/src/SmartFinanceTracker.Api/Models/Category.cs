namespace SmartFinanceTracker.Api.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public TransactionType Type { get; set; }
    public decimal? MonthlyBudgetLimit { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = [];
    public ICollection<ReceiptItem> ReceiptItems { get; set; } = [];
}
