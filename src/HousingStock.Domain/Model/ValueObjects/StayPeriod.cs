namespace HousingStock.Domain.Model.ValueObjects;

public sealed record StayPeriod
{
    public DateOnly StartDate { get; }
    public DateOnly EndDate { get; }

    public StayPeriod(DateOnly startDate, DateOnly endDate)
    {
        if (startDate >= endDate)
            throw new DomainException("Дата початку проживання має бути меншою за дату завершення.");

        StartDate = startDate;
        EndDate = endDate;
    }

    public bool OverlapsWith(StayPeriod other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return StartDate < other.EndDate && other.StartDate < EndDate;
    }

    public override string ToString() => $"{StartDate:yyyy-MM-dd} — {EndDate:yyyy-MM-dd}";
}
