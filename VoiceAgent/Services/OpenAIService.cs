using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace VoiceAgent.Services;

public class OpenAIService
{
    private readonly HttpClient _httpClient;
    private readonly string? _apiKey;

    public OpenAIService(IConfiguration configuration)
    {
        _apiKey = configuration["OpenAI:ApiKey"];
        _httpClient = new HttpClient();
        if (!string.IsNullOrEmpty(_apiKey))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _apiKey);
        }
    }

    public async Task<int?> ParseRatingAsync(string speechText, int maxValue = 5)
    {
        if (string.IsNullOrEmpty(_apiKey)) return null;

        var prompt = $"Extract a numeric rating from the user's speech. " +
                     $"The rating should be between 1 and {maxValue}. " +
                     $"Return ONLY the number, nothing else. " +
                     $"If no clear number can be extracted, return 0.";

        var result = await CallChatCompletionAsync(prompt, speechText, 5);
        if (int.TryParse(result?.Trim(), out var rating) && rating >= 1 && rating <= maxValue)
            return rating;
        return null;
    }

    public async Task<string> AnalyzeSentimentAsync(string text)
    {
        if (string.IsNullOrEmpty(_apiKey)) return "neutral";

        var prompt = "Analyze the sentiment of the following customer feedback. " +
                     "Return ONLY one word: 'positive', 'neutral', or 'negative'.";

        var result = await CallChatCompletionAsync(prompt, text, 10);
        var sentiment = result?.Trim().ToLower() ?? "neutral";
        return sentiment is "positive" or "neutral" or "negative" ? sentiment : "neutral";
    }

    public async Task<OrderDetailsExtracted> ExtractOrderDetailsAsync(string speechText)
    {
        if (string.IsNullOrEmpty(_apiKey))
            return new OrderDetailsExtracted(speechText, 1, null, null);

        var prompt = "Extract order details from customer speech. " +
                     "Return a JSON object with these fields:\n" +
                     "- \"item_name\": the product/item name (string, required)\n" +
                     "- \"quantity\": numeric quantity (integer, default 1)\n" +
                     "- \"unit\": unit of measurement like kg, pieces, liters, boxes, etc. (string or null)\n" +
                     "- \"notes\": any special instructions or notes (string or null)\n" +
                     "Return ONLY valid JSON, no other text.";

        var result = await CallChatCompletionAsync(prompt, speechText, 200);
        try
        {
            using var doc = JsonDocument.Parse(result ?? "{}");
            var root = doc.RootElement;
            return new OrderDetailsExtracted(
                root.TryGetProperty("item_name", out var item) ? item.GetString() ?? speechText : speechText,
                root.TryGetProperty("quantity", out var qty) ? qty.GetInt32() : 1,
                root.TryGetProperty("unit", out var unit) ? unit.GetString() : null,
                root.TryGetProperty("notes", out var notes) ? notes.GetString() : null
            );
        }
        catch
        {
            return new OrderDetailsExtracted(speechText, 1, null, null);
        }
    }

    private async Task<string?> CallChatCompletionAsync(string systemPrompt, string userMessage, int maxTokens)
    {
        try
        {
            var requestBody = new
            {
                model = "gpt-4o-mini",
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userMessage }
                },
                max_tokens = maxTokens,
                temperature = 0
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("https://api.openai.com/v1/chat/completions", content);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseJson);
            return doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();
        }
        catch
        {
            return null;
        }
    }
}

public record OrderDetailsExtracted(string ItemName, int Quantity, string? Unit, string? Notes);
