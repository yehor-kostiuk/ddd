namespace HousingStock.Domain.Model.ValueObjects;

public sealed record ReservationId
{
    public Guid Value { get; }

    public ReservationId(Guid value)
    {
        if (value == Guid.Empty)
            throw new DomainException("Ідентифікатор бронювання не може бути порожнім.");

        Value = value;
    }

    public static ReservationId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
