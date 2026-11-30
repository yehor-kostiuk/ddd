namespace HousingStock.Domain.Model.ValueObjects;

public sealed record EmployeeId
{
    public Guid Value { get; }

    public EmployeeId(Guid value)
    {
        if (value == Guid.Empty)
            throw new DomainException("Ідентифікатор працівника не може бути порожнім.");

        Value = value;
    }

    public static EmployeeId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
