namespace SmartFinanceTracker.Api.Models;

public enum TransactionType
{
    Expense,
    Income
}

public enum ReceiptStatus
{
    Pending,
    Parsed,
    Failed,
    Confirmed
}
