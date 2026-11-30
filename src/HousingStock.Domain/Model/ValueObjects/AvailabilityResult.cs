namespace HousingStock.Domain.Model.ValueObjects;

public sealed record AvailabilityResult
{
    public bool IsAvailable { get; }
    public string? Reason { get; }

    private AvailabilityResult(bool isAvailable, string? reason)
    {
        IsAvailable = isAvailable;
        Reason = reason;
    }

    public static AvailabilityResult Available() => new(true, null);

    public static AvailabilityResult Unavailable(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Потрібно вказати причину недоступності місця.");

        return new(false, reason);
    }
}
