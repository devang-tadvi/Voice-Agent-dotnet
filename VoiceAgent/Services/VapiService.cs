using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VoiceAgent.Services;

public class VapiService
{
    private readonly HttpClient _httpClient;
    private readonly string? _apiKey;
    private readonly string? _phoneNumberId;
    private readonly string? _assistantId;
    private readonly string _baseUrl;
    private const string VapiApiBase = "https://api.vapi.ai";

    public VapiService(IConfiguration configuration)
    {
        _apiKey = configuration["Vapi:ApiKey"];
        _phoneNumberId = configuration["Vapi:PhoneNumberId"];
        _assistantId = configuration["Vapi:AssistantId"];
        _baseUrl = configuration["App:BaseUrl"] ?? "http://localhost:5000";

        _httpClient = new HttpClient();
        if (!string.IsNullOrEmpty(_apiKey))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _apiKey);
        }
    }

    /// <summary>
    /// Create a Vapi assistant for feedback collection
    /// </summary>
    public async Task<string?> CreateFeedbackAssistantAsync()
    {
        var assistant = new
        {
            name = "ERP Feedback Agent",
            model = new
            {
                provider = "openai",
                model = "gpt-4o-mini",
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = @"You are a friendly customer feedback agent for an ERP system. 
Your task is to collect product satisfaction feedback from the customer.

Ask these questions one by one:
1. On a scale of 1 to 5, how satisfied are you with our product overall?
2. On a scale of 1 to 5, how would you rate the quality of our products?
3. On a scale of 1 to 5, how would you rate our customer service?
4. On a scale of 1 to 10, how likely are you to recommend us to others?
5. Do you have any additional comments or suggestions?

Be conversational and friendly. After all questions, thank them and end the call.
When you have all answers, call the 'saveFeedback' function with the collected data."
                    }
                }
            },
            voice = new
            {
                provider = "11labs",
                voiceId = "21m00Tcm4TlvDq8ikWAM" // Rachel voice
            },
            firstMessage = "Hello! This is a quick call from our team to get your feedback on our products and services. It'll only take a couple of minutes. Shall we begin?",
            endCallMessage = "Thank you so much for your valuable feedback! Have a wonderful day!",
            serverUrl = $"{_baseUrl}/api/vapi/webhook",
            endCallFunctionEnabled = true,
            functions = new[]
            {
                new
                {
                    name = "saveFeedback",
                    description = "Save the collected feedback after all questions are answered",
                    parameters = new
                    {
                        type = "object",
                        properties = new Dictionary<string, object>
                        {
                            ["overallSatisfaction"] = new { type = "integer", description = "Overall satisfaction 1-5" },
                            ["productQuality"] = new { type = "integer", description = "Product quality rating 1-5" },
                            ["serviceRating"] = new { type = "integer", description = "Service rating 1-5" },
                            ["recommendationScore"] = new { type = "integer", description = "NPS score 1-10" },
                            ["comments"] = new { type = "string", description = "Additional comments" }
                        }
                    }
                }
            }
        };

        var json = JsonSerializer.Serialize(assistant);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync($"{VapiApiBase}/assistant", content);

        if (!response.IsSuccessStatusCode) return null;

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);
        return doc.RootElement.GetProperty("id").GetString();
    }

    /// <summary>
    /// Create a Vapi assistant for order collection (inbound)
    /// </summary>
    public async Task<string?> CreateOrderAssistantAsync()
    {
        var assistant = new
        {
            name = "ERP Order Agent",
            model = new
            {
                provider = "openai",
                model = "gpt-4o-mini",
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = @"You are a helpful order-taking agent for an ERP system.
Your task is to help customers place orders over the phone.

Follow this flow:
1. Greet the customer and ask for their name
2. Ask what item they would like to order (item name, quantity, and unit like kg/pieces/liters)
3. Confirm the item details
4. Ask if they want to add more items
5. If yes, repeat steps 2-4
6. When done, summarize the full order and confirm

After confirmation, call the 'saveOrder' function with all order items.
Be conversational, patient, and helpful. Repeat back details to confirm."
                    }
                }
            },
            voice = new
            {
                provider = "11labs",
                voiceId = "21m00Tcm4TlvDq8ikWAM"
            },
            firstMessage = "Welcome! Thank you for calling. I can help you place an order. May I have your name please?",
            endCallMessage = "Your order has been placed successfully. We'll process it shortly. Thank you for calling!",
            serverUrl = $"{_baseUrl}/api/vapi/webhook",
            endCallFunctionEnabled = true,
            functions = new[]
            {
                new
                {
                    name = "saveOrder",
                    description = "Save the order after customer confirms all items",
                    parameters = new
                    {
                        type = "object",
                        properties = new Dictionary<string, object>
                        {
                            ["customerName"] = new { type = "string", description = "Customer's name" },
                            ["items"] = new
                            {
                                type = "array",
                                description = "List of ordered items",
                                items = new
                                {
                                    type = "object",
                                    properties = new Dictionary<string, object>
                                    {
                                        ["itemName"] = new { type = "string", description = "Item name" },
                                        ["quantity"] = new { type = "integer", description = "Quantity" },
                                        ["unit"] = new { type = "string", description = "Unit (kg, pieces, liters, boxes)" },
                                        ["notes"] = new { type = "string", description = "Special instructions" }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        };

        var json = JsonSerializer.Serialize(assistant);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync($"{VapiApiBase}/assistant", content);

        if (!response.IsSuccessStatusCode) return null;

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);
        return doc.RootElement.GetProperty("id").GetString();
    }

    /// <summary>
    /// Initiate an outbound call via Vapi
    /// </summary>
    public async Task<VapiCallResult?> InitiateOutboundCallAsync(string phoneNumber, string? assistantId = null)
    {
        var targetAssistantId = assistantId ?? _assistantId;
        if (string.IsNullOrEmpty(targetAssistantId))
            return null;

        var payload = new
        {
            assistantId = targetAssistantId,
            phoneNumberId = _phoneNumberId,
            customer = new
            {
                number = phoneNumber
            }
        };

        var json = JsonSerializer.Serialize(payload);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync($"{VapiApiBase}/call/phone", content);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            return new VapiCallResult { Success = false, Error = error };
        }

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);
        var callId = doc.RootElement.GetProperty("id").GetString();

        return new VapiCallResult { Success = true, CallId = callId };
    }

    /// <summary>
    /// Get call details from Vapi
    /// </summary>
    public async Task<JsonDocument?> GetCallAsync(string callId)
    {
        var response = await _httpClient.GetAsync($"{VapiApiBase}/call/{callId}");
        if (!response.IsSuccessStatusCode) return null;

        var json = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(json);
    }

    /// <summary>
    /// List recent calls from Vapi
    /// </summary>
    public async Task<JsonDocument?> ListCallsAsync(int limit = 50)
    {
        var response = await _httpClient.GetAsync($"{VapiApiBase}/call?limit={limit}");
        if (!response.IsSuccessStatusCode) return null;

        var json = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(json);
    }
}

public class VapiCallResult
{
    public bool Success { get; set; }
    public string? CallId { get; set; }
    public string? Error { get; set; }
}
