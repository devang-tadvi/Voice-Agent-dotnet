namespace VoiceAgent.Models;

public class Order
{
    public int Id { get; set; }
    public string CustomerPhone { get; set; } = string.Empty;
    public string? CustomerName { get; set; }
    public string? CallSid { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public string? Unit { get; set; }       // kg, pieces, liters, boxes, etc.
    public string? Notes { get; set; }
    public string Status { get; set; } = "pending"; // pending, confirmed, processing, delivered
    public string? Transcript { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
