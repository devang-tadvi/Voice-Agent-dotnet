using System.Collections.Concurrent;
using VoiceAgent.Models;

namespace VoiceAgent.Services;

public class OrderCollectionService
{
    private readonly ConcurrentDictionary<string, OrderCallData> _activeCalls = new();
    private readonly OpenAIService _openAI;

    public OrderCollectionService(OpenAIService openAI)
    {
        _openAI = openAI;
    }

    public void StartOrderCall(string callSid, string callerPhone)
    {
        _activeCalls[callSid] = new OrderCallData
        {
            CallerPhone = callerPhone
        };
    }

    public void RecordName(string callSid, string name)
    {
        if (_activeCalls.TryGetValue(callSid, out var data))
        {
            data.CustomerName = name.Trim();
            data.TranscriptParts.Add($"Name: {name}");
        }
    }

    public async Task RecordOrderItemAsync(string callSid, string speechText)
    {
        if (!_activeCalls.TryGetValue(callSid, out var data)) return;

        data.TranscriptParts.Add($"Order: {speechText}");
        var details = await _openAI.ExtractOrderDetailsAsync(speechText);
        data.Items.Add(details);
    }

    public async Task<List<Order>> SaveOrdersAsync(string callSid, AppDbContext db)
    {
        if (!_activeCalls.TryRemove(callSid, out var data))
            return new List<Order>();

        var transcript = string.Join("\n", data.TranscriptParts);
        var savedOrders = new List<Order>();

        foreach (var item in data.Items)
        {
            var order = new Order
            {
                CustomerPhone = data.CallerPhone,
                CustomerName = data.CustomerName,
                CallSid = callSid,
                ItemName = item.ItemName,
                Quantity = item.Quantity,
                Unit = item.Unit,
                Notes = item.Notes,
                Status = "pending",
                Transcript = transcript
            };
            db.Orders.Add(order);
            savedOrders.Add(order);
        }

        if (savedOrders.Count > 0)
            await db.SaveChangesAsync();

        return savedOrders;
    }

    private class OrderCallData
    {
        public string CallerPhone { get; set; } = string.Empty;
        public string? CustomerName { get; set; }
        public List<OrderDetailsExtracted> Items { get; set; } = new();
        public List<string> TranscriptParts { get; set; } = new();
    }
}
