using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartFinanceTracker.Api.Data;
using SmartFinanceTracker.Api.DTOs;
using SmartFinanceTracker.Api.Models;
using SmartFinanceTracker.Api.Services;

namespace SmartFinanceTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReceiptsController(
    AppDbContext db,
    IReceiptParserService parser,
    IWebHostEnvironment env,
    ILogger<ReceiptsController> logger) : ControllerBase
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp"
    };

    private string UploadsDir => Path.Combine(env.ContentRootPath, "uploads", "receipts");

    // GET /api/receipts
    [HttpGet]
    public async Task<ActionResult<List<ReceiptResponse>>> GetAll()
    {
        var receipts = await db.Receipts
            .AsNoTracking()
            .Include(r => r.Items)
                .ThenInclude(i => i.Category)
            .OrderByDescending(r => r.UploadedAt)
            .ToListAsync();

        return Ok(receipts.Select(MapToResponse).ToList());
    }

    // GET /api/receipts/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReceiptResponse>> GetById(int id)
    {
        var receipt = await db.Receipts
            .AsNoTracking()
            .Include(r => r.Items)
                .ThenInclude(i => i.Category)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (receipt is null)
        {
            return NotFound();
        }

        return Ok(MapToResponse(receipt));
    }

    // GET /api/receipts/1/image
    [HttpGet("{id:int}/image")]
    public async Task<IActionResult> GetImage(int id)
    {
        var receipt = await db.Receipts
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);

        if (receipt is null)
        {
            return NotFound();
        }

        if (!System.IO.File.Exists(receipt.StoragePath))
        {
            return NotFound(new { message = "Plik paragonu nie istnieje na dysku." });
        }

        return PhysicalFile(receipt.StoragePath, receipt.ContentType);
    }

    // POST /api/receipts
    [HttpPost]
    [RequestSizeLimit(MaxFileSizeBytes)]
    public async Task<ActionResult<ReceiptResponse>> Upload(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { message = "Nie przesłano pliku." });
        }

        if (file.Length > MaxFileSizeBytes)
        {
            return BadRequest(new { message = "Plik jest za duży (maks. 10 MB)." });
        }

        if (!AllowedContentTypes.TryGetValue(file.ContentType, out var extension))
        {
            return BadRequest(new { message = "Dozwolone formaty to JPG, PNG i WebP." });
        }

        Directory.CreateDirectory(UploadsDir);

        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(UploadsDir, storedFileName);

        byte[] imageBytes;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms, cancellationToken);
            imageBytes = ms.ToArray();
        }

        await System.IO.File.WriteAllBytesAsync(fullPath, imageBytes, cancellationToken);

        var receipt = new Receipt
        {
            OriginalFileName = Path.GetFileName(file.FileName),
            StoragePath = fullPath,
            ContentType = file.ContentType,
            FileSizeBytes = file.Length,
            UploadedAt = DateTimeOffset.UtcNow,
            Status = ReceiptStatus.Pending
        };

        db.Receipts.Add(receipt);
        await db.SaveChangesAsync(cancellationToken);

        var expenseCategories = await db.Categories
            .AsNoTracking()
            .Where(c => c.Type == TransactionType.Expense)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

        var categoryByName = expenseCategories
            .ToDictionary(c => c.Name, c => c, StringComparer.OrdinalIgnoreCase);

        var parsed = await parser.ParseAsync(
            imageBytes,
            file.ContentType,
            expenseCategories.Select(c => c.Name).ToList(),
            cancellationToken
        );

        if (parsed is null)
        {
            logger.LogInformation("Receipt {ReceiptId} saved for manual entry (AI unavailable).", receipt.Id);
            receipt.Status = ReceiptStatus.Failed;
        }
        else
        {
            receipt.Status = ReceiptStatus.Parsed;
            receipt.ShopName = parsed.Shop;
            receipt.ReceiptDate = parsed.Date;
            receipt.TotalAmount = parsed.Total;

            foreach (var item in parsed.Items)
            {
                categoryByName.TryGetValue(item.Category, out var matchedCategory);

                receipt.Items.Add(new ReceiptItem
                {
                    Name = item.Name,
                    Quantity = item.Quantity > 0 ? item.Quantity : 1,
                    TotalPrice = item.Price,
                    CategoryId = matchedCategory?.Id,
                    Category = matchedCategory
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = receipt.Id }, MapToResponse(receipt));
    }

    // POST /api/receipts/1/confirm
    [HttpPost("{id:int}/confirm")]
    public async Task<ActionResult<ReceiptResponse>> Confirm(int id, ConfirmReceiptRequest request)
    {
        var receipt = await db.Receipts
            .Include(r => r.Items)
            .Include(r => r.Transactions)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (receipt is null)
        {
            return NotFound();
        }

        if (receipt.Status == ReceiptStatus.Confirmed)
        {
            return Conflict(new { message = "Ten paragon został już zatwierdzony." });
        }

        var categoryIds = request.Items.Select(i => i.CategoryId).Distinct().ToList();
        var validCategories = await db.Categories
            .AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id) && c.Type == TransactionType.Expense)
            .ToDictionaryAsync(c => c.Id);

        if (validCategories.Count != categoryIds.Count)
        {
            return BadRequest(new { message = "Jedna lub więcej podanych kategorii nie istnieje lub nie jest kategorią wydatków." });
        }

        db.ReceiptItems.RemoveRange(receipt.Items);
        receipt.Items.Clear();

        foreach (var item in request.Items)
        {
            receipt.Items.Add(new ReceiptItem
            {
                Name = item.Name.Trim(),
                Quantity = item.Quantity,
                TotalPrice = item.TotalPrice,
                CategoryId = item.CategoryId,
                Category = validCategories[item.CategoryId]
            });
        }

        receipt.ShopName = request.ShopName?.Trim();
        receipt.ReceiptDate = request.Date;
        receipt.TotalAmount = request.Items.Sum(i => i.TotalPrice);
        receipt.Status = ReceiptStatus.Confirmed;

        var descriptionBase = string.IsNullOrWhiteSpace(receipt.ShopName)
            ? $"Paragon #{receipt.Id}"
            : receipt.ShopName;

        var groupedByCategory = request.Items.GroupBy(i => i.CategoryId);
        foreach (var group in groupedByCategory)
        {
            db.Transactions.Add(new Transaction
            {
                Amount = group.Sum(i => i.TotalPrice),
                Date = request.Date,
                Type = TransactionType.Expense,
                Description = descriptionBase,
                CategoryId = group.Key,
                ReceiptId = receipt.Id
            });
        }

        await db.SaveChangesAsync();

        return Ok(MapToResponse(receipt));
    }

    private static ReceiptResponse MapToResponse(Receipt receipt)
    {
        var items = receipt.Items
            .Select(i => new ReceiptItemResponse(
                i.Id,
                i.Name,
                i.Quantity,
                i.TotalPrice,
                i.CategoryId,
                i.Category?.Name
            ))
            .ToList();

        return new ReceiptResponse(
            receipt.Id,
            receipt.OriginalFileName,
            receipt.ContentType,
            receipt.FileSizeBytes,
            receipt.UploadedAt,
            receipt.Status,
            receipt.ShopName,
            receipt.ReceiptDate,
            receipt.TotalAmount,
            items
        );
    }
}
