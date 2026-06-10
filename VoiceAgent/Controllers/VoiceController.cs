using Microsoft.AspNetCore.Mvc;
using Twilio.TwiML;
using Twilio.TwiML.Voice;
using VoiceAgent.Models;
using VoiceAgent.Services;

namespace VoiceAgent.Controllers;

[ApiController]
[Route("api/voice")]
public class VoiceController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TwilioService _twilio;
    private readonly FeedbackCollectionService _feedback;

    public VoiceController(AppDbContext db, TwilioService twilio, FeedbackCollectionService feedback)
    {
        _db = db;
        _twilio = twilio;
        _feedback = feedback;
    }

    [HttpPost("welcome")]
    public IActionResult Welcome([FromQuery] int callId)
    {
        var response = new VoiceResponse();
        response.Say("Hello! This is an automated call from our team. " +
                     "We would love to get your feedback on our products and services. " +
                     "This will only take a couple of minutes.",
            voice: "Polly.Joanna");

        var gather = new Gather(
            input: new List<Gather.InputEnum> { Gather.InputEnum.Speech },
            action: new Uri($"{_twilio.BaseUrl}/api/voice/question/1?callId={callId}"),
            method: Twilio.Http.HttpMethod.Post,
            speechTimeout: "auto",
            language: "en-US");

        gather.Say("On a scale of 1 to 5, how satisfied are you with our product overall? " +
                   "Please say a number from 1 to 5.",
            voice: "Polly.Joanna");

        response.Append(gather);
        response.Say("We didn't receive any input. Thank you for your time. Goodbye!");
        response.Hangup();

        return Content(response.ToString(), "application/xml");
    }

    [HttpPost("question/{questionNumber}")]
    public async Task<IActionResult> Question(int questionNumber, [FromQuery] int callId)
    {
        var speechResult = Request.Form["SpeechResult"].ToString();

        // Record the answer for the previous question
        var prevQuestion = questionNumber - 1;
        if (!string.IsNullOrEmpty(speechResult) && prevQuestion >= 1)
        {
            await _feedback.RecordAnswerAsync(callId, prevQuestion, speechResult);
        }

        // If we've finished all questions, save feedback
        if (questionNumber > 5)
        {
            await _feedback.SaveFeedbackAsync(callId, _db);
        }

        var response = new VoiceResponse();

        if (questionNumber > 5)
        {
            response.Say("Thank you so much for your valuable feedback! " +
                         "We truly appreciate your time. Have a great day! Goodbye!",
                voice: "Polly.Joanna");
            response.Hangup();
            return Content(response.ToString(), "application/xml");
        }

        var questions = new Dictionary<int, string>
        {
            [2] = "On a scale of 1 to 5, how would you rate the quality of our products?",
            [3] = "On a scale of 1 to 5, how would you rate our customer service?",
            [4] = "On a scale of 1 to 10, how likely are you to recommend us to others?",
            [5] = "Do you have any additional comments or suggestions for us? Please share your thoughts."
        };

        var gather = new Gather(
            input: new List<Gather.InputEnum> { Gather.InputEnum.Speech },
            action: new Uri($"{_twilio.BaseUrl}/api/voice/question/{questionNumber + 1}?callId={callId}"),
            method: Twilio.Http.HttpMethod.Post,
            speechTimeout: "auto",
            language: "en-US");

        if (questions.TryGetValue(questionNumber, out var questionText))
            gather.Say(questionText, voice: "Polly.Joanna");

        response.Append(gather);
        response.Say("We didn't receive any input. Moving to the next question.");
        response.Redirect(new Uri($"{_twilio.BaseUrl}/api/voice/question/{questionNumber + 1}?callId={callId}"));

        return Content(response.ToString(), "application/xml");
    }

    [HttpPost("status")]
    public async Task<IActionResult> Status([FromQuery] int callId)
    {
        var callStatus = Request.Form["CallStatus"].ToString();
        var callDuration = Request.Form["CallDuration"].ToString();

        if (callId > 0)
        {
            var callRecord = await _db.FeedbackCalls.FindAsync(callId);
            if (callRecord != null)
            {
                var terminalStatuses = new[] { "completed", "busy", "no-answer", "canceled", "failed" };
                if (terminalStatuses.Contains(callStatus))
                {
                    callRecord.Status = callStatus;
                    if (int.TryParse(callDuration, out var duration))
                        callRecord.DurationSeconds = duration;
                    await _db.SaveChangesAsync();

                    if (callStatus != "completed")
                        await _feedback.SaveFeedbackAsync(callId, _db);
                }
            }
        }

        return Content("<Response/>", "application/xml");
    }
}
