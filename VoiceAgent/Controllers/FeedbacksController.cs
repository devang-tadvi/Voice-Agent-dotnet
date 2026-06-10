using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VoiceAgent.Models;

namespace VoiceAgent.Controllers;

[ApiController]
[Route("api/feedbacks")]
public class FeedbacksController : ControllerBase
{
    private readonly AppDbContext _db;

    public FeedbacksController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(int skip = 0, int limit = 100)
    {
        var feedbacks = await _db.Feedbacks
            .OrderByDescending(f => f.CreatedAt)
            .Skip(skip).Take(limit).ToListAsync();
        return Ok(feedbacks);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(int id)
    {
        var feedback = await _db.Feedbacks.FindAsync(id);
        if (feedback == null) return NotFound("Feedback not found");
        return Ok(feedback);
    }

    [HttpGet("customer/{customerId}")]
    public async Task<IActionResult> GetByCustomer(int customerId)
    {
        var feedbacks = await _db.Feedbacks
            .Where(f => f.CustomerId == customerId).ToListAsync();
        if (feedbacks.Count == 0) return NotFound("No feedback found for this customer");
        return Ok(feedbacks);
    }

    [HttpGet("stats/summary")]
    public async Task<IActionResult> Stats()
    {
        var total = await _db.Feedbacks.CountAsync();
        var avgSatisfaction = await _db.Feedbacks.AverageAsync(f => (double?)f.OverallSatisfaction);
        var avgProduct = await _db.Feedbacks.AverageAsync(f => (double?)f.ProductQualityRating);
        var avgService = await _db.Feedbacks.AverageAsync(f => (double?)f.ServiceRating);
        var avgNps = await _db.Feedbacks.AverageAsync(f => (double?)f.RecommendationScore);

        var sentimentCounts = await _db.Feedbacks
            .Where(f => f.Sentiment != null)
            .GroupBy(f => f.Sentiment)
            .Select(g => new { Sentiment = g.Key, Count = g.Count() })
            .ToListAsync();

        return Ok(new
        {
            totalFeedbacks = total,
            averageOverallSatisfaction = avgSatisfaction.HasValue ? Math.Round(avgSatisfaction.Value, 2) : (double?)null,
            averageProductQuality = avgProduct.HasValue ? Math.Round(avgProduct.Value, 2) : (double?)null,
            averageServiceRating = avgService.HasValue ? Math.Round(avgService.Value, 2) : (double?)null,
            averageNpsScore = avgNps.HasValue ? Math.Round(avgNps.Value, 2) : (double?)null,
            sentimentDistribution = sentimentCounts.ToDictionary(x => x.Sentiment!, x => x.Count)
        });
    }
}
