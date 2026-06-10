namespace VoiceAgent.Models;

public class Feedback
{
    public int Id { get; set; }
    public int CallId { get; set; }
    public int CustomerId { get; set; }
    public int? OverallSatisfaction { get; set; }    // 1-5
    public int? ProductQualityRating { get; set; }   // 1-5
    public int? ServiceRating { get; set; }          // 1-5
    public int? RecommendationScore { get; set; }    // 1-10 NPS
    public string? Comments { get; set; }
    public string? Sentiment { get; set; }           // positive, neutral, negative
    public string? Transcript { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
