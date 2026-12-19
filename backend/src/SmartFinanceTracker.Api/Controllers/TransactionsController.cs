using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartFinanceTracker.Api.Data;
using SmartFinanceTracker.Api.DTOs;
using SmartFinanceTracker.Api.Models;

namespace SmartFinanceTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TransactionsController(AppDbContext db) : ControllerBase
{
    // GET /api/transactions?year=2026&month=12&type=Expense&categoryId=1
    [HttpGet]
    public async Task<ActionResult<List<TransactionResponse>>> GetAll(
        [FromQuery] int? year,
        [FromQuery] int? month,
        [FromQuery] TransactionType? type,
        [FromQuery] int? categoryId)
    {
        var query = db.Transactions.AsNoTracking();

        if (year is not null)
        {
            query = query.Where(t => t.Date.Year == year);
        }

        if (month is not null)
        {
            query = query.Where(t => t.Date.Month == month);
        }

        if (type is not null)
        {
            query = query.Where(t => t.Type == type);
        }

        if (categoryId is not null)
        {
            query = query.Where(t => t.CategoryId == categoryId);
        }

        var transactions = await query
            .OrderByDescending(t => t.Date)
            .ThenByDescending(t => t.Id)
            .Select(t => new TransactionResponse(
                t.Id,
                t.Amount,
                t.Date,
                t.Type,
                t.Description,
                t.CategoryId,
                t.Category.Name,
                t.ReceiptId
            ))
            .ToListAsync();

        return Ok(transactions);
    }

    // GET /api/transactions/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<TransactionResponse>> GetById(int id)
    {
        var transaction = await db.Transactions
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new TransactionResponse(
                t.Id,
                t.Amount,
                t.Date,
                t.Type,
                t.Description,
                t.CategoryId,
                t.Category.Name,
                t.ReceiptId
            ))
            .FirstOrDefaultAsync();

        if (transaction is null)
        {
            return NotFound();
        }

        return Ok(transaction);
    }

    // POST /api/transactions
    [HttpPost]
    public async Task<ActionResult<TransactionResponse>> Create(CreateTransactionRequest request)
    {
        var category = await db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CategoryId);

        if (category is null)
        {
            return BadRequest(new { message = $"Kategoria o ID {request.CategoryId} nie istnieje." });
        }

        if (category.Type != request.Type)
        {
            return BadRequest(new { message = $"Kategoria '{category.Name}' jest typu {category.Type}, a transakcja ma typ {request.Type}." });
        }

        var transaction = new Transaction
        {
            Amount = request.Amount,
            Date = request.Date,
            Type = request.Type,
            Description = request.Description.Trim(),
            CategoryId = request.CategoryId
        };

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync();

        var response = new TransactionResponse(
            transaction.Id,
            transaction.Amount,
            transaction.Date,
            transaction.Type,
            transaction.Description,
            transaction.CategoryId,
            category.Name,
            transaction.ReceiptId
        );

        return CreatedAtAction(nameof(GetById), new { id = transaction.Id }, response);
    }

    // PUT /api/transactions/1
    [HttpPut("{id:int}")]
    public async Task<ActionResult<TransactionResponse>> Update(int id, UpdateTransactionRequest request)
    {
        var transaction = await db.Transactions.FindAsync(id);
        if (transaction is null)
        {
            return NotFound();
        }

        var category = await db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CategoryId);

        if (category is null)
        {
            return BadRequest(new { message = $"Kategoria o ID {request.CategoryId} nie istnieje." });
        }

        if (category.Type != request.Type)
        {
            return BadRequest(new { message = $"Kategoria '{category.Name}' jest typu {category.Type}, a transakcja ma typ {request.Type}." });
        }

        transaction.Amount = request.Amount;
        transaction.Date = request.Date;
        transaction.Type = request.Type;
        transaction.Description = request.Description.Trim();
        transaction.CategoryId = request.CategoryId;

        await db.SaveChangesAsync();

        return Ok(new TransactionResponse(
            transaction.Id,
            transaction.Amount,
            transaction.Date,
            transaction.Type,
            transaction.Description,
            transaction.CategoryId,
            category.Name,
            transaction.ReceiptId
        ));
    }

    // DELETE /api/transactions/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var transaction = await db.Transactions.FindAsync(id);
        if (transaction is null)
        {
            return NotFound();
        }

        db.Transactions.Remove(transaction);
        await db.SaveChangesAsync();

        return NoContent();
    }

    // GET /api/transactions/summary?year=2026&month=12
    [HttpGet("summary")]
    public async Task<ActionResult<MonthlySummaryResponse>> GetMonthlySummary(
        [FromQuery] int year,
        [FromQuery] int month)
    {
        if (month is < 1 or > 12 || year is < 2000 or > 2100)
        {
            return BadRequest(new { message = "Podaj poprawny rok (2000-2100) i miesiąc (1-12)." });
        }

        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1);

        var monthTransactions = await db.Transactions
            .AsNoTracking()
            .Where(t => t.Date >= start && t.Date < end)
            .ToListAsync();

        var totalIncome = monthTransactions
            .Where(t => t.Type == TransactionType.Income)
            .Sum(t => t.Amount);

        var totalExpense = monthTransactions
            .Where(t => t.Type == TransactionType.Expense)
            .Sum(t => t.Amount);

        var spentByCategory = monthTransactions
            .Where(t => t.Type == TransactionType.Expense)
            .GroupBy(t => t.CategoryId)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));

        var expenseCategories = await db.Categories
            .AsNoTracking()
            .Where(c => c.Type == TransactionType.Expense)
            .OrderBy(c => c.Name)
            .ToListAsync();

        var categorySummaries = expenseCategories
            .Select(c =>
            {
                var spent = spentByCategory.GetValueOrDefault(c.Id, 0m);
                var isOver = c.MonthlyBudgetLimit is not null && spent > c.MonthlyBudgetLimit.Value;
                return new CategorySummaryResponse(c.Id, c.Name, spent, c.MonthlyBudgetLimit, isOver);
            })
            .ToList();

        return Ok(new MonthlySummaryResponse(
            year,
            month,
            totalIncome,
            totalExpense,
            totalIncome - totalExpense,
            categorySummaries
        ));
    }
}
