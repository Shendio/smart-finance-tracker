using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartFinanceTracker.Api.Data;
using SmartFinanceTracker.Api.DTOs;
using SmartFinanceTracker.Api.Models;

namespace SmartFinanceTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController(AppDbContext db) : ControllerBase
{
    // GET /api/categories?type=Expense
    [HttpGet]
    public async Task<ActionResult<List<CategoryResponse>>> GetAll([FromQuery] TransactionType? type)
    {
        var query = db.Categories.AsNoTracking();

        if (type is not null)
        {
            query = query.Where(c => c.Type == type);
        }

        var categories = await query
            .OrderBy(c => c.Type)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryResponse(c.Id, c.Name, c.Type, c.MonthlyBudgetLimit))
            .ToListAsync();

        return Ok(categories);
    }

    // GET /api/categories/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CategoryResponse>> GetById(int id)
    {
        var category = await db.Categories
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryResponse(c.Id, c.Name, c.Type, c.MonthlyBudgetLimit))
            .FirstOrDefaultAsync();

        if (category is null)
        {
            return NotFound();
        }

        return Ok(category);
    }

    // POST /api/categories
    [HttpPost]
    public async Task<ActionResult<CategoryResponse>> Create(CreateCategoryRequest request)
    {
        var name = request.Name.Trim();

        var exists = await db.Categories.AnyAsync(c => c.Name == name);
        if (exists)
        {
            return Conflict(new { message = $"Kategoria '{name}' już istnieje." });
        }

        var category = new Category
        {
            Name = name,
            Type = request.Type,
            MonthlyBudgetLimit = request.MonthlyBudgetLimit
        };

        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var response = new CategoryResponse(category.Id, category.Name, category.Type, category.MonthlyBudgetLimit);
        return CreatedAtAction(nameof(GetById), new { id = category.Id }, response);
    }

    // PUT /api/categories/1
    [HttpPut("{id:int}")]
    public async Task<ActionResult<CategoryResponse>> Update(int id, UpdateCategoryRequest request)
    {
        var category = await db.Categories.FindAsync();
        if (category is null)
        {
            return NotFound();
        }

        var name = request.Name.Trim();

        var duplicate = await db.Categories.AnyAsync(c => c.Name == name && c.Id != id);
        if (duplicate)
        {
            return Conflict(new { message = $"Kategoria '{name}' już istnieje." });
        }

        category.Name = name;
        category.Type = request.Type;
        category.MonthlyBudgetLimit = request.MonthlyBudgetLimit;

        await db.SaveChangesAsync();

        return Ok(new CategoryResponse(category.Id, category.Name, category.Type, category.MonthlyBudgetLimit));
    }

    // DELETE /api/categories/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await db.Categories.FindAsync(id);
        if (category is null)
        {
            return NotFound();
        }

        var isUsed = await db.Transactions.AnyAsync(t => t.CategoryId == id);
        if (isUsed)
        {
            return Conflict(new { message = "Nie można usunąć kategorii, która ma przypisane transakcje." });
        }

        db.Categories.Remove(category);
        await db.SaveChangesAsync();

        return NoContent();
    }
}
