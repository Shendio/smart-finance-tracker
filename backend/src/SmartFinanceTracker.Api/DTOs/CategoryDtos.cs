using System.ComponentModel.DataAnnotations;
using SmartFinanceTracker.Api.Models;

namespace SmartFinanceTracker.Api.DTOs;

public record CategoryResponse(
    int Id,
    string Name,
    TransactionType Type,
    decimal? MonthlyBudgetLimit
);

public record CreateCategoryRequest(
    [Required, MaxLength(100)] string Name,
    TransactionType Type = TransactionType.Expense,
    [Range(0, 1_000_000)] decimal? MonthlyBudgetLimit = null
);

public record UpdateCategoryRequest(
    [Required, MaxLength(100)] string Name,
    TransactionType Type,
    [Range(0, 1_000_000)] decimal? MonthlyBudgetLimit
);
