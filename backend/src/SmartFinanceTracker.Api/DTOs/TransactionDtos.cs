using System.ComponentModel.DataAnnotations;
using SmartFinanceTracker.Api.Models;

namespace SmartFinanceTracker.Api.DTOs;

public record TransactionResponse(
    int Id,
    decimal Amount,
    DateOnly Date,
    TransactionType Type,
    string Description,
    int CategoryId,
    string CategoryName,
    int? ReceiptId
);

public record CreateTransactionRequest(
    [Range(0.01, 1_000_000)] decimal Amount,
    DateOnly Date,
    TransactionType Type,
    [MaxLength(250)] string Description,
    int CategoryId
);

public record UpdateTransactionRequest(
    [Range(0.01, 1_000_000)] decimal Amount,
    DateOnly Date,
    TransactionType Type,
    [MaxLength(250)] string Description,
    int CategoryId
);

public record CategorySummaryResponse(
    int CategoryId,
    string CategoryName,
    decimal Spent,
    decimal? MonthlyBudgetLimit,
    bool IsOverBudget
);

public record MonthlySummaryResponse(
    int Year,
    int Month,
    decimal TotalIncome,
    decimal TotalExpense,
    decimal Balance,
    List<CategorySummaryResponse> Categories
);
