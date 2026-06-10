namespace VoiceAgent.DTOs;

public record CustomerCreateDto(string Name, string PhoneNumber, string? Email, string? Company);

public record CallInitiateDto(int CustomerId);

public record CallInitiateBulkDto(List<int> CustomerIds);

public record OrderUpdateStatusDto(string Status);
