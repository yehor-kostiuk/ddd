namespace HousingStock.Domain.Model.ValueObjects;

public sealed record PlacementApproval
{
    public Guid ApprovalId { get; }
    public PlaceId PlaceId { get; }
    public StayPeriod ApprovedPeriod { get; }

    public PlacementApproval(Guid approvalId, PlaceId placeId, StayPeriod approvedPeriod)
    {
        if (approvalId == Guid.Empty)
            throw new DomainException("Ідентифікатор погодження не може бути порожнім.");

        PlaceId = placeId ?? throw new DomainException("Погодження має містити ідентифікатор місця.");
        ApprovedPeriod = approvedPeriod ?? throw new DomainException("Погодження має містити період проживання.");
        ApprovalId = approvalId;
    }
}
