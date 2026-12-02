namespace HousingStock.Integration.Contracts;

public sealed record PlacementApprovedV1
{
    public required Guid MessageId { get; init; }
    public required int Version { get; init; }
    public required Guid CorrelationId { get; init; }
    public required Guid ApprovalId { get; init; }
    public required Guid PlaceId { get; init; }
    public required Guid EmployeeId { get; init; }
    public required DateOnly StartDate { get; init; }
    public required DateOnly EndDate { get; init; }
    public required long Revision { get; init; }
    public required DateTimeOffset OccurredAtUtc { get; init; }
    public required string StateCode { get; init; }
}
