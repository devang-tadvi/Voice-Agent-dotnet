namespace VoiceAgent.Models;

public class FeedbackCall
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string? CallSid { get; set; }
    public string Status { get; set; } = "initiated"; // initiated, ringing, in_progress, completed, failed
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }
    public int? DurationSeconds { get; set; }
}
