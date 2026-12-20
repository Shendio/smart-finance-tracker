using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartFinanceTracker.Api.Services;

public class GeminiReceiptParserService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<GeminiReceiptParserService> logger) : IReceiptParserService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<ParsedReceiptResult?> ParseAsync(
        byte[] imageBytes,
        string contentType,
        IReadOnlyList<string> allowedCategories,
        CancellationToken cancellationToken = default)
    {
        var apiKey = configuration["AI_API_KEY"];
        var baseUrl = configuration["AI_BASE_URL"]?.TrimEnd('/');
        var model = configuration["AI_MODEL"];

        if (string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(baseUrl) ||
            string.IsNullOrWhiteSpace(model) ||
            allowedCategories.Count == 0)
        {
            logger.LogWarning("AI parser skipped: missing AI configuration or categories.");
            return null;
        }

        var base64 = Convert.ToBase64String(imageBytes);
        var payload = BuildPayload(model, base64, contentType, allowedCategories);
        var jsonPayload = JsonSerializer.Serialize(payload);
        var endpoint = $"{baseUrl}/chat/completions";

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                using var response = await httpClient.SendAsync(request, cancellationToken);

                if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
                {
                    logger.LogWarning("AI API returned {StatusCode} on attempt {Attempt}.", response.StatusCode, attempt);
                    if (attempt < 3)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
                        continue;
                    }
                    return null;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    logger.LogError("AI API failed with {StatusCode}: {Body}", response.StatusCode, errorBody);
                    return null;
                }

                var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
                return ExtractResult(responseJson);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                logger.LogError(ex, "AI receipt parsing failed on attempt {Attempt}.", attempt);
                return null;
            }
        }

        return null;
    }

    private static object BuildPayload(
        string model,
        string base64,
        string contentType,
        IReadOnlyList<string> allowedCategories)
    {
        return new
        {
            model,
            messages = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "text",
                            text = "Przeanalizuj zdjęcie paragonu. Dla każdej pozycji odczytaj nazwę, ilość oraz cenę końcową po rabacie i przypisz jedną najbardziej pasującą kategorię z dozwolonej listy. Datę podaj w formacie YYYY-MM-DD."
                        },
                        new
                        {
                            type = "image_url",
                            image_url = new
                            {
                                url = $"data:{contentType};base64,{base64}"
                            }
                        }
                    }
                }
            },
            response_format = new
            {
                type = "json_schema",
                json_schema = new
                {
                    name = "receipt_extraction",
                    strict = true,
                    schema = new
                    {
                        type = "object",
                        properties = new
                        {
                            shop = new { type = new[] { "string", "null" } },
                            date = new { type = new[] { "string", "null" } },
                            total = new { type = new[] { "number", "null" } },
                            items = new
                            {
                                type = "array",
                                items = new
                                {
                                    type = "object",
                                    properties = new
                                    {
                                        name = new { type = "string" },
                                        quantity = new { type = "number" },
                                        price = new { type = "number" },
                                        category = new
                                        {
                                            type = "string",
                                            @enum = allowedCategories
                                        }
                                    },
                                    required = new[] { "name", "quantity", "price", "category" },
                                    additionalProperties = false
                                }
                            }
                        },
                        required = new[] { "shop", "date", "total", "items" },
                        additionalProperties = false
                    }
                }
            }
        };
    }

    private ParsedReceiptResult? ExtractResult(string responseJson)
    {
        var envelope = JsonSerializer.Deserialize<ChatCompletionEnvelope>(responseJson, JsonOptions);
        var content = envelope?.Choices?.FirstOrDefault()?.Message?.Content;

        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var raw = JsonSerializer.Deserialize<RawParsedReceipt>(content, JsonOptions);
        if (raw is null)
        {
            return null;
        }

        DateOnly? parsedDate = null;
        if (DateOnly.TryParse(raw.Date, out var d))
        {
            parsedDate = d;
        }

        var items = (raw.Items ?? [])
            .Select(i => new ParsedReceiptItem(i.Name, i.Quantity, i.Price, i.Category))
            .ToList();

        return new ParsedReceiptResult(raw.Shop, parsedDate, raw.Total, items);
    }

    private sealed class ChatCompletionEnvelope
    {
        public List<Choice>? Choices { get; set; }
    }

    private sealed class Choice
    {
        public Message? Message { get; set; }
    }

    private sealed class Message
    {
        public string? Content { get; set; }
    }

    private sealed class RawParsedReceipt
    {
        public string? Shop { get; set; }
        public string? Date { get; set; }
        public decimal? Total { get; set; }
        public List<RawParsedItem>? Items { get; set; }
    }

    private sealed class RawParsedItem
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("quantity")]
        public decimal Quantity { get; set; }

        [JsonPropertyName("price")]
        public decimal Price { get; set; }

        [JsonPropertyName("category")]
        public string Category { get; set; } = string.Empty;
    }
}
