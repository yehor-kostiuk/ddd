using System.Text.Json;

namespace PlacementCoordination.Integration.Outgoing;

public sealed record PlacementApproved(
    Guid EventId,
    Guid ApprovalId,
    Guid PlaceId,
    Guid EmployeeId,
    Guid ApprovedById,
    DateOnly StartDate,
    DateOnly EndDate,
    DateTimeOffset ApprovedAtUtc);

public sealed record PlacementApprovalMessage(
    Guid MessageId,
    int Version,
    Guid CorrelationId,
    Guid ApprovalId,
    Guid PlaceId,
    Guid EmployeeId,
    DateOnly StartDate,
    DateOnly EndDate,
    long Revision,
    DateTimeOffset OccurredAtUtc,
    string StateCode);

public sealed class PlacementRequest
{
    public const string AuthorizedRole = "PlacementCoordinator";

    public Guid Id { get; }
    public Guid PlaceId { get; }
    public Guid EmployeeId { get; }
    public DateOnly StartDate { get; }
    public DateOnly EndDate { get; }
    public string Status { get; private set; } = "PendingApproval";
    public long Revision { get; private set; }
    public PlacementApproved? ApprovedFact { get; private set; }
    public PlacementApprovalMessage? Pending { get; private set; }

    public PlacementRequest(Guid id, Guid placeId, Guid employeeId, DateOnly startDate, DateOnly endDate)
    {
        if (id == Guid.Empty || placeId == Guid.Empty || employeeId == Guid.Empty)
            throw new InvalidOperationException("Ідентифікатори заявки, місця та працівника мають бути непорожніми.");
        if (startDate >= endDate)
            throw new InvalidOperationException("Дата заїзду має передувати даті виїзду.");

        Id = id;
        PlaceId = placeId;
        EmployeeId = employeeId;
        StartDate = startDate;
        EndDate = endDate;
    }

    public void Approve(Guid approvedById, string approverRole, DateTimeOffset now)
    {
        if (Status != "PendingApproval" || Pending is not null || now == default)
            throw new InvalidOperationException("Неможливо погодити заявку в поточному стані.");

        if (approvedById == Guid.Empty || approverRole != AuthorizedRole)
            throw new InvalidOperationException("Недостатньо повноважень для остаточного погодження службового розміщення.");

        Revision++;
        var approvalId = Guid.NewGuid();
        var eventId = Guid.NewGuid();

        ApprovedFact = new PlacementApproved(
            eventId, approvalId, PlaceId, EmployeeId, approvedById, StartDate, EndDate, now);

        Pending = new PlacementApprovalMessage(
            MessageId: eventId,
            Version: 1,
            CorrelationId: Id,
            ApprovalId: approvalId,
            PlaceId: PlaceId,
            EmployeeId: EmployeeId,
            StartDate: StartDate,
            EndDate: EndDate,
            Revision: Revision,
            OccurredAtUtc: now,
            StateCode: "APPROVED");

        Status = "Approved";
    }

    public string PendingJson() =>
        JsonSerializer.Serialize(Pending ?? throw new InvalidOperationException("Немає підготовленого повідомлення."));

    public void Acknowledge(Guid messageId)
    {
        if (Pending?.MessageId != messageId)
            throw new InvalidOperationException("Невірний ідентифікатор підтвердження повідомлення.");

        Pending = null;
    }
}
