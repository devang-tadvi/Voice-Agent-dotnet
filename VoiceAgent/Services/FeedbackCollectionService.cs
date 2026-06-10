using System.Collections.Concurrent;
using VoiceAgent.Models;

namespace VoiceAgent.Services;

public class FeedbackCollectionService
{
    private readonly ConcurrentDictionary<int, FeedbackData> _activeCalls = new();
    private readonly OpenAIService _openAI;

    public FeedbackCollectionService(OpenAIService openAI)
    {
        _openAI = openAI;
    }

    public void StartFeedback(int callId, int customerId)
    {
        _activeCalls[callId] = new FeedbackData { CustomerId = customerId };
    }

    public async Task RecordAnswerAsync(int callId, int questionNumber, string speechText)
    {
        if (!_activeCalls.TryGetValue(callId, out var data)) return;

        data.TranscriptParts.Add($"Q{questionNumber}: {speechText}");

        switch (questionNumber)
        {
            case 1:
                data.OverallSatisfaction = await _openAI.ParseRatingAsync(speechText, 5);
                break;
            case 2:
                data.ProductQualityRating = await _openAI.ParseRatingAsync(speechText, 5);
                break;
            case 3:
                data.ServiceRating = await _openAI.ParseRatingAsync(speechText, 5);
                break;
            case 4:
                data.RecommendationScore = await _openAI.ParseRatingAsync(speechText, 10);
                break;
            case 5:
                data.Comments = speechText;
                break;
        }
    }

    public async Task<Feedback?> SaveFeedbackAsync(int callId, AppDbContext db)
    {
        if (!_activeCalls.TryRemove(callId, out var data)) return null;

        var transcript = string.Join("\n", data.TranscriptParts);
        var sentimentText = data.Comments ?? transcript;
        var sentiment = await _openAI.AnalyzeSentimentAsync(sentimentText);

        var feedback = new Feedback
        {
            CallId = callId,
            CustomerId = data.CustomerId,
            OverallSatisfaction = data.OverallSatisfaction,
            ProductQualityRating = data.ProductQualityRating,
            ServiceRating = data.ServiceRating,
            RecommendationScore = data.RecommendationScore,
            Comments = data.Comments,
            Sentiment = sentiment,
            Transcript = transcript
        };

        db.Feedbacks.Add(feedback);

        var call = await db.FeedbackCalls.FindAsync(callId);
        if (call != null)
        {
            call.Status = "completed";
            call.EndedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync();
        return feedback;
    }

    private class FeedbackData
    {
        public int CustomerId { get; set; }
        public int? OverallSatisfaction { get; set; }
        public int? ProductQualityRating { get; set; }
        public int? ServiceRating { get; set; }
        public int? RecommendationScore { get; set; }
        public string? Comments { get; set; }
        public List<string> TranscriptParts { get; set; } = new();
    }
}
