namespace HousingStock.Domain.Model.ValueObjects;

public sealed record PlaceId
{
    public Guid Value { get; }

    public PlaceId(Guid value)
    {
        if (value == Guid.Empty)
            throw new DomainException("Ідентифікатор місця розміщення не може бути порожнім.");

        Value = value;
    }

    public static PlaceId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
