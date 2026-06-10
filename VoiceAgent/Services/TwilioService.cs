using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

namespace VoiceAgent.Services;

public class TwilioService
{
    private readonly string? _accountSid;
    private readonly string? _authToken;
    private readonly string? _fromNumber;
    private readonly string _baseUrl;

    public TwilioService(IConfiguration configuration)
    {
        _accountSid = configuration["Twilio:AccountSid"];
        _authToken = configuration["Twilio:AuthToken"];
        _fromNumber = configuration["Twilio:PhoneNumber"];
        _baseUrl = configuration["App:BaseUrl"] ?? "http://localhost:5000";

        if (!string.IsNullOrEmpty(_accountSid) && !string.IsNullOrEmpty(_authToken))
        {
            TwilioClient.Init(_accountSid, _authToken);
        }
    }

    public string InitiateCall(string toNumber, int callId)
    {
        var call = CallResource.Create(
            to: new PhoneNumber(toNumber),
            from: new PhoneNumber(_fromNumber),
            url: new Uri($"{_baseUrl}/api/voice/welcome?callId={callId}"),
            statusCallback: new Uri($"{_baseUrl}/api/voice/status?callId={callId}"),
            statusCallbackEvent: new List<string> { "initiated", "ringing", "answered", "completed" },
            statusCallbackMethod: Twilio.Http.HttpMethod.Post
        );
        return call.Sid;
    }

    public string BaseUrl => _baseUrl;
}
