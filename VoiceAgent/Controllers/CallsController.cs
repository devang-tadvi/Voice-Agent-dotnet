using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VoiceAgent.DTOs;
using VoiceAgent.Models;
using VoiceAgent.Services;

namespace VoiceAgent.Controllers;

[ApiController]
[Route("api/calls")]
public class CallsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TwilioService _twilio;
    private readonly FeedbackCollectionService _feedback;

    public CallsController(AppDbContext db, TwilioService twilio, FeedbackCollectionService feedback)
    {
        _db = db;
        _twilio = twilio;
        _feedback = feedback;
    }

    [HttpPost("initiate")]
    public async Task<IActionResult> Initiate([FromBody] CallInitiateDto dto)
    {
        var customer = await _db.Customers.FindAsync(dto.CustomerId);
        if (customer == null) return NotFound("Customer not found");

        var callRecord = new FeedbackCall { CustomerId = customer.Id, Status = "initiated" };
        _db.FeedbackCalls.Add(callRecord);
        await _db.SaveChangesAsync();

        _feedback.StartFeedback(callRecord.Id, customer.Id);

        try
        {
            var callSid = _twilio.InitiateCall(customer.PhoneNumber, callRecord.Id);
            callRecord.CallSid = callSid;
            callRecord.Status = "ringing";
            await _db.SaveChangesAsync();
            return Ok(new { message = "Call initiated", callId = callRecord.Id, callSid });
        }
        catch (Exception ex)
        {
            callRecord.Status = "failed";
            await _db.SaveChangesAsync();
            return StatusCode(500, new { error = $"Failed to initiate call: {ex.Message}" });
        }
    }

    [HttpPost("initiate-bulk")]
    public async Task<IActionResult> InitiateBulk([FromBody] CallInitiateBulkDto dto)
    {
        var results = new List<object>();

        foreach (var customerId in dto.CustomerIds)
        {
            var customer = await _db.Customers.FindAsync(customerId);
            if (customer == null)
            {
                results.Add(new { customerId, status = "not_found" });
                continue;
            }

            var callRecord = new FeedbackCall { CustomerId = customer.Id, Status = "initiated" };
            _db.FeedbackCalls.Add(callRecord);
            await _db.SaveChangesAsync();

            _feedback.StartFeedback(callRecord.Id, customer.Id);

            try
            {
                var callSid = _twilio.InitiateCall(customer.PhoneNumber, callRecord.Id);
                callRecord.CallSid = callSid;
                callRecord.Status = "ringing";
                await _db.SaveChangesAsync();
                results.Add(new { customerId, callId = callRecord.Id, status = "initiated" });
            }
            catch (Exception ex)
            {
                callRecord.Status = "failed";
                await _db.SaveChangesAsync();
                results.Add(new { customerId, status = "failed", error = ex.Message });
            }
        }

        return Ok(new { results });
    }

    [HttpGet]
    public async Task<IActionResult> List(int skip = 0, int limit = 50)
    {
        var calls = await _db.FeedbackCalls
            .OrderByDescending(c => c.StartedAt)
            .Skip(skip).Take(limit).ToListAsync();
        return Ok(calls);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(int id)
    {
        var call = await _db.FeedbackCalls.FindAsync(id);
        if (call == null) return NotFound("Call not found");
        return Ok(call);
    }
}
