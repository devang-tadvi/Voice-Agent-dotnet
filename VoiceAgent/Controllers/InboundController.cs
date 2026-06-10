using Microsoft.AspNetCore.Mvc;
using Twilio.TwiML;
using Twilio.TwiML.Voice;
using VoiceAgent.Models;
using VoiceAgent.Services;

namespace VoiceAgent.Controllers;

[ApiController]
[Route("api/inbound")]
public class InboundController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly OrderCollectionService _orderService;
    private readonly IConfiguration _config;
    private string BaseUrl => _config["App:BaseUrl"] ?? "http://localhost:5000";

    public InboundController(AppDbContext db, OrderCollectionService orderService, IConfiguration config)
    {
        _db = db;
        _orderService = orderService;
        _config = config;
    }

    [HttpPost("answer")]
    public IActionResult Answer()
    {
        var callSid = Request.Form["CallSid"].ToString();
        var caller = Request.Form["From"].ToString();

        _orderService.StartOrderCall(callSid, caller);

        var response = new VoiceResponse();
        response.Say("Welcome! Thank you for calling. I can help you place an order. " +
                     "First, may I have your name please?",
            voice: "Polly.Joanna");

        var gather = new Gather(
            input: new List<Gather.InputEnum> { Gather.InputEnum.Speech },
            action: new Uri($"{BaseUrl}/api/inbound/collect-name"),
            method: Twilio.Http.HttpMethod.Post,
            speechTimeout: "auto",
            language: "en-US");
        response.Append(gather);

        response.Say("Sorry, I didn't catch that. Goodbye!");
        response.Hangup();

        return Content(response.ToString(), "application/xml");
    }

    [HttpPost("collect-name")]
    public IActionResult CollectName()
    {
        var callSid = Request.Form["CallSid"].ToString();
        var speechResult = Request.Form["SpeechResult"].ToString();

        _orderService.RecordName(callSid, speechResult);

        var response = new VoiceResponse();
        response.Say($"Thank you, {speechResult}. " +
                     "Please tell me what item you would like to order, including the quantity. " +
                     "For example, say: 10 kilograms of rice, or 5 pieces of motor oil.",
            voice: "Polly.Joanna");

        var gather = new Gather(
            input: new List<Gather.InputEnum> { Gather.InputEnum.Speech },
            action: new Uri($"{BaseUrl}/api/inbound/collect-item"),
            method: Twilio.Http.HttpMethod.Post,
            speechTimeout: "auto",
            language: "en-US");
        response.Append(gather);

        response.Say("Sorry, I didn't catch that. Let me try again.");
        response.Redirect(new Uri($"{BaseUrl}/api/inbound/ask-item"));

        return Content(response.ToString(), "application/xml");
    }

    [HttpPost("ask-item")]
    public IActionResult AskItem()
    {
        var response = new VoiceResponse();
        var gather = new Gather(
            input: new List<Gather.InputEnum> { Gather.InputEnum.Speech },
            action: new Uri($"{BaseUrl}/api/inbound/collect-item"),
            method: Twilio.Http.HttpMethod.Post,
            speechTimeout: "auto",
            language: "en-US");
        gather.Say("Please tell me the item name and quantity you'd like to order.",
            voice: "Polly.Joanna");
        response.Append(gather);

        response.Say("I didn't receive any input. Goodbye!");
        response.Hangup();

        return Content(response.ToString(), "application/xml");
    }

    [HttpPost("collect-item")]
    public async Task<IActionResult> CollectItem()
    {
        var callSid = Request.Form["CallSid"].ToString();
        var speechResult = Request.Form["SpeechResult"].ToString();

        await _orderService.RecordOrderItemAsync(callSid, speechResult);

        var response = new VoiceResponse();
        response.Say($"Got it. I've noted: {speechResult}. " +
                     "Would you like to add another item? Say yes or no.",
            voice: "Polly.Joanna");

        var gather = new Gather(
            input: new List<Gather.InputEnum> { Gather.InputEnum.Speech },
            action: new Uri($"{BaseUrl}/api/inbound/more-items"),
            method: Twilio.Http.HttpMethod.Post,
            speechTimeout: "auto",
            language: "en-US");
        response.Append(gather);

        response.Redirect(new Uri($"{BaseUrl}/api/inbound/confirm"));

        return Content(response.ToString(), "application/xml");
    }

    [HttpPost("more-items")]
    public IActionResult MoreItems()
    {
        var speechResult = Request.Form["SpeechResult"].ToString().ToLower();
        var response = new VoiceResponse();

        var yesWords = new[] { "yes", "yeah", "yep", "sure", "another", "more", "one more" };
        if (yesWords.Any(w => speechResult.Contains(w)))
        {
            var gather = new Gather(
                input: new List<Gather.InputEnum> { Gather.InputEnum.Speech },
                action: new Uri($"{BaseUrl}/api/inbound/collect-item"),
                method: Twilio.Http.HttpMethod.Post,
                speechTimeout: "auto",
                language: "en-US");
            gather.Say("Please tell me the next item and quantity.", voice: "Polly.Joanna");
            response.Append(gather);
            response.Redirect(new Uri($"{BaseUrl}/api/inbound/confirm"));
        }
        else
        {
            response.Redirect(new Uri($"{BaseUrl}/api/inbound/confirm"));
        }

        return Content(response.ToString(), "application/xml");
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm()
    {
        var callSid = Request.Form["CallSid"].ToString();
        var savedOrders = await _orderService.SaveOrdersAsync(callSid, _db);

        var response = new VoiceResponse();
        if (savedOrders.Count > 0)
        {
            var summary = string.Join(", ",
                savedOrders.Select(o => $"{o.Quantity} {o.Unit ?? "units"} of {o.ItemName}"));
            response.Say($"Your order has been placed successfully. " +
                         $"You ordered: {summary}. " +
                         $"We will process it shortly. Thank you for calling! Goodbye!",
                voice: "Polly.Joanna");
        }
        else
        {
            response.Say("I'm sorry, I wasn't able to capture your order. " +
                         "Please try calling again. Goodbye!",
                voice: "Polly.Joanna");
        }

        response.Hangup();
        return Content(response.ToString(), "application/xml");
    }
}
