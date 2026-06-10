using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using VoiceAgent.Models;
using VoiceAgent.Services;

namespace VoiceAgent.Controllers;

[ApiController]
[Route("api/vapi")]
public class VapiController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly VapiService _vapi;

    public VapiController(AppDbContext db, VapiService vapi)
    {
        _db = db;
        _vapi = vapi;
    }

    /// <summary>
    /// Initiate an outbound feedback call via Vapi
    /// </summary>
    [HttpPost("calls/feedback")]
    public async Task<IActionResult> InitiateFeedbackCall([FromBody] VapiCallRequest request)
    {
        var customer = await _db.Customers.FindAsync(request.CustomerId);
        if (customer == null) return NotFound("Customer not found");

        var result = await _vapi.InitiateOutboundCallAsync(
            customer.PhoneNumber,
            request.AssistantId);

        if (result == null || !result.Success)
            return StatusCode(500, new { error = result?.Error ?? "Vapi not configured" });

        // Track the call
        var callRecord = new FeedbackCall
        {
            CustomerId = customer.Id,
            CallSid = result.CallId,
            Status = "initiated"
        };
        _db.FeedbackCalls.Add(callRecord);
        await _db.SaveChangesAsync();

        return Ok(new { message = "Vapi call initiated", callId = callRecord.Id, vapiCallId = result.CallId });
    }

    /// <summary>
    /// Initiate an outbound order call via Vapi (agent calls customer to take order)
    /// </summary>
    [HttpPost("calls/order")]
    public async Task<IActionResult> InitiateOrderCall([FromBody] VapiCallRequest request)
    {
        var customer = await _db.Customers.FindAsync(request.CustomerId);
        if (customer == null) return NotFound("Customer not found");

        var result = await _vapi.InitiateOutboundCallAsync(
            customer.PhoneNumber,
            request.AssistantId);

        if (result == null || !result.Success)
            return StatusCode(500, new { error = result?.Error ?? "Vapi not configured" });

        return Ok(new { message = "Vapi order call initiated", vapiCallId = result.CallId });
    }

    /// <summary>
    /// Create a feedback assistant in Vapi
    /// </summary>
    [HttpPost("assistants/feedback")]
    public async Task<IActionResult> CreateFeedbackAssistant()
    {
        var assistantId = await _vapi.CreateFeedbackAssistantAsync();
        if (assistantId == null)
            return StatusCode(500, new { error = "Failed to create assistant. Check Vapi API key." });

        return Ok(new { assistantId, message = "Feedback assistant created. Use this ID in calls." });
    }

    /// <summary>
    /// Create an order assistant in Vapi
    /// </summary>
    [HttpPost("assistants/order")]
    public async Task<IActionResult> CreateOrderAssistant()
    {
        var assistantId = await _vapi.CreateOrderAssistantAsync();
        if (assistantId == null)
            return StatusCode(500, new { error = "Failed to create assistant. Check Vapi API key." });

        return Ok(new { assistantId, message = "Order assistant created. Use this ID in calls." });
    }

    /// <summary>
    /// Vapi server webhook - receives function calls and events from Vapi
    /// </summary>
    [HttpPost("webhook")]
    public async Task<IActionResult> Webhook()
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync();

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        var messageType = root.TryGetProperty("message", out var message)
            ? message.GetProperty("type").GetString()
            : null;

        switch (messageType)
        {
            case "function-call":
                return await HandleFunctionCall(message);

            case "end-of-call-report":
                await HandleEndOfCallReport(message);
                return Ok();

            case "status-update":
                // Call status changed (queued, ringing, in-progress, ended)
                return Ok();

            default:
                return Ok();
        }
    }

    private async Task<IActionResult> HandleFunctionCall(JsonElement message)
    {
        var functionCall = message.GetProperty("functionCall");
        var functionName = functionCall.GetProperty("name").GetString();
        var parameters = functionCall.GetProperty("parameters");

        switch (functionName)
        {
            case "saveFeedback":
                return await SaveFeedbackFromVapi(message, parameters);

            case "saveOrder":
                return await SaveOrderFromVapi(message, parameters);

            default:
                return Ok(new { result = "Unknown function" });
        }
    }

    private async Task<IActionResult> SaveFeedbackFromVapi(JsonElement message, JsonElement parameters)
    {
        // Extract call info
        var callId = message.TryGetProperty("call", out var call)
            ? call.TryGetProperty("id", out var id) ? id.GetString() : null
            : null;

        var customerPhone = message.TryGetProperty("call", out var callObj)
            ? callObj.TryGetProperty("customer", out var cust)
                ? cust.TryGetProperty("number", out var num) ? num.GetString() : null
                : null
            : null;

        // Parse feedback data
        var feedback = new Feedback
        {
            CallId = 0,
            CustomerId = 0,
            OverallSatisfaction = parameters.TryGetProperty("overallSatisfaction", out var os) ? os.GetInt32() : null,
            ProductQualityRating = parameters.TryGetProperty("productQuality", out var pq) ? pq.GetInt32() : null,
            ServiceRating = parameters.TryGetProperty("serviceRating", out var sr) ? sr.GetInt32() : null,
            RecommendationScore = parameters.TryGetProperty("recommendationScore", out var rs) ? rs.GetInt32() : null,
            Comments = parameters.TryGetProperty("comments", out var c) ? c.GetString() : null,
            Sentiment = DetermineSentiment(parameters),
            Transcript = $"Vapi Call: {callId}"
        };

        // Try to find the tracked call
        if (!string.IsNullOrEmpty(callId))
        {
            var trackedCall = _db.FeedbackCalls.FirstOrDefault(fc => fc.CallSid == callId);
            if (trackedCall != null)
            {
                feedback.CallId = trackedCall.Id;
                feedback.CustomerId = trackedCall.CustomerId;
                trackedCall.Status = "completed";
                trackedCall.EndedAt = DateTime.UtcNow;
            }
        }

        _db.Feedbacks.Add(feedback);
        await _db.SaveChangesAsync();

        return Ok(new { result = "Feedback saved successfully. Thank the customer and end the call." });
    }

    private async Task<IActionResult> SaveOrderFromVapi(JsonElement message, JsonElement parameters)
    {
        var callId = message.TryGetProperty("call", out var call)
            ? call.TryGetProperty("id", out var id) ? id.GetString() : null
            : null;

        var customerPhone = message.TryGetProperty("call", out var callObj)
            ? callObj.TryGetProperty("customer", out var cust)
                ? cust.TryGetProperty("number", out var num) ? num.GetString() : null
                : null
            : null;

        var customerName = parameters.TryGetProperty("customerName", out var cn) ? cn.GetString() : null;

        if (parameters.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
            {
                var order = new Order
                {
                    CustomerPhone = customerPhone ?? "unknown",
                    CustomerName = customerName,
                    CallSid = callId,
                    ItemName = item.TryGetProperty("itemName", out var iName) ? iName.GetString() ?? "unknown" : "unknown",
                    Quantity = item.TryGetProperty("quantity", out var qty) ? qty.GetInt32() : 1,
                    Unit = item.TryGetProperty("unit", out var unit) ? unit.GetString() : null,
                    Notes = item.TryGetProperty("notes", out var notes) ? notes.GetString() : null,
                    Status = "pending",
                    Transcript = $"Vapi Call: {callId}"
                };
                _db.Orders.Add(order);
            }
            await _db.SaveChangesAsync();
        }

        return Ok(new { result = "Order saved successfully. Confirm the order to the customer and end the call." });
    }

    private async Task HandleEndOfCallReport(JsonElement message)
    {
        // Optionally store call transcript/recording
        var callId = message.TryGetProperty("call", out var call)
            ? call.TryGetProperty("id", out var id) ? id.GetString() : null
            : null;

        var transcript = message.TryGetProperty("transcript", out var t) ? t.GetString() : null;

        if (!string.IsNullOrEmpty(callId))
        {
            var trackedCall = _db.FeedbackCalls.FirstOrDefault(fc => fc.CallSid == callId);
            if (trackedCall != null)
            {
                if (trackedCall.Status != "completed")
                    trackedCall.Status = "completed";
                trackedCall.EndedAt = DateTime.UtcNow;

                // Update transcript in feedback if exists
                var feedback = _db.Feedbacks.FirstOrDefault(f => f.CallId == trackedCall.Id);
                if (feedback != null && !string.IsNullOrEmpty(transcript))
                    feedback.Transcript = transcript;

                await _db.SaveChangesAsync();
            }
        }
    }

    private static string DetermineSentiment(JsonElement parameters)
    {
        var overall = parameters.TryGetProperty("overallSatisfaction", out var os) ? os.GetInt32() : 3;
        var nps = parameters.TryGetProperty("recommendationScore", out var rs) ? rs.GetInt32() : 5;

        if (overall >= 4 && nps >= 7) return "positive";
        if (overall <= 2 || nps <= 3) return "negative";
        return "neutral";
    }

    /// <summary>
    /// Get a Vapi call's details
    /// </summary>
    [HttpGet("calls/{callId}")]
    public async Task<IActionResult> GetCall(string callId)
    {
        var result = await _vapi.GetCallAsync(callId);
        if (result == null) return NotFound("Call not found");
        return Ok(JsonSerializer.Deserialize<object>(result.RootElement.GetRawText()));
    }

    /// <summary>
    /// List recent Vapi calls
    /// </summary>
    [HttpGet("calls")]
    public async Task<IActionResult> ListCalls(int limit = 50)
    {
        var result = await _vapi.ListCallsAsync(limit);
        if (result == null) return StatusCode(500, "Failed to fetch calls from Vapi");
        return Ok(JsonSerializer.Deserialize<object>(result.RootElement.GetRawText()));
    }
}

public class VapiCallRequest
{
    public int CustomerId { get; set; }
    public string? AssistantId { get; set; }
}
