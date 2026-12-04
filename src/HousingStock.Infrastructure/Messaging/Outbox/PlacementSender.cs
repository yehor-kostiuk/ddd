using HousingStock.Integration.Validation;
using PlacementCoordination.Integration.Outgoing;

namespace HousingStock.Infrastructure.Messaging.Outbox;

public sealed record OutboxItem(Guid MessageId, string Json, bool Sent);

public sealed record SenderState(
    Guid RequestId,
    Guid PlaceId,
    Guid EmployeeId,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    OutboxItem? Outbox);

public sealed class PlacementSender
{
    public SenderState State { get; private set; }

    public PlacementSender(PlacementRequest initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        if (initial.Status != "PendingApproval")
            throw new InvalidOperationException("Очікується заявка у стані PendingApproval.");

        State = new SenderState(
            initial.Id,
            initial.PlaceId,
            initial.EmployeeId,
            initial.StartDate,
            initial.EndDate,
            initial.Status,
            null);
    }

    public void Approve(
        Guid approvedById,
        string approverRole,
        DateTimeOffset now,
        bool failBeforeCommit = false)
    {
        if (State.Status != "PendingApproval")
            throw new InvalidOperationException("Заявка вже оброблена або не перебуває в стані PendingApproval.");

        var request = new PlacementRequest(
            State.RequestId,
            State.PlaceId,
            State.EmployeeId,
            State.StartDate,
            State.EndDate);

        request.Approve(approvedById, approverRole, now);
        var rawJson = request.PendingJson();

        var valid = PlacementApprovalContract.Parse(rawJson, now);
        var canonical = PlacementApprovalContract.Canonical(valid);

        var next = State with
        {
            Status = request.Status,
            Outbox = new OutboxItem(valid.MessageId, canonical, Sent: false)
        };

        if (failBeforeCommit)
            throw new IOException("simulated_sender_failure");

        State = next;
    }

    public void Deliver(Action<string> send, bool loseAcknowledgement = false)
    {
        ArgumentNullException.ThrowIfNull(send);
        var item = State.Outbox ?? throw new InvalidOperationException("У вихідній скриньці немає повідомлення для доставлення.");

        if (item.Sent)
            return;

        send(item.Json);

        if (loseAcknowledgement)
            throw new IOException("acknowledgement_lost");

        State = State with { Outbox = item with { Sent = true } };
    }
}
