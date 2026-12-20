namespace SmartFinanceTracker.Api.Services;

public record ParsedReceiptItem(
    string Name,
    decimal Quantity,
    decimal Price,
    string Category
);

public record ParsedReceiptResult(
    string? Shop,
    DateOnly? Date,
    decimal? Total,
    List<ParsedReceiptItem> Items
);

public interface IReceiptParserService
{
    Task<ParsedReceiptResult?> ParseAsync(
        byte[] imageBytes,
        string contentType,
        IReadOnlyList<string> allowedCategories,
        CancellationToken cancellationToken = default
    );
}
