using System.ComponentModel.DataAnnotations;
using SmartFinanceTracker.Api.Models;

namespace SmartFinanceTracker.Api.DTOs;

public record ReceiptItemResponse(
    int Id,
    string Name,
    decimal Quantity,
    decimal TotalPrice,
    int? CategoryId,
    string? CategoryName
);

public record ReceiptResponse(
    int Id,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    DateTimeOffset UploadedAt,
    ReceiptStatus Status,
    string? ShopName,
    DateOnly? ReceiptDate,
    decimal? TotalAmount,
    List<ReceiptItemResponse> Items
);

public record ConfirmReceiptItemRequest(
    [Required, MaxLength(200)] string Name,
    [Range(0.001, 100_000)] decimal Quantity,
    [Range(0.01, 1_000_000)] decimal TotalPrice,
    int CategoryId
);

public record ConfirmReceiptRequest(
    [MaxLength(150)] string? ShopName,
    DateOnly Date,
    [Required, MinLength(1)] List<ConfirmReceiptItemRequest> Items
);
