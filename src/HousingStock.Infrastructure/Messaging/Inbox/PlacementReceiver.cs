using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;
using HousingStock.Integration.Translation;
using HousingStock.Integration.Validation;

namespace HousingStock.Infrastructure.Messaging.Inbox;

public enum Receipt
{
    Applied,
    Duplicate
}

public sealed record ReceiverState(
    AccommodationPlaceState Place,
    Dictionary<Guid, string> Inbox,
    Dictionary<(Guid CorrelationId, long Revision), string> Revisions,
    int AppliedCount);

public sealed class PlacementReceiver(AccommodationPlace initial)
{
    private ReceiverState state = new(initial.ToState(), [], [], 0);

    public ReceiverState State => state with
    {
        Inbox = new(state.Inbox),
        Revisions = new(state.Revisions)
    };

    public Receipt Handle(string json, DateTimeOffset now, bool failBeforeCommit = false)
    {
        // 1. Валідація контракту та приведення до канонічного вигляду (UTC)
        var message = PlacementApprovalContract.Parse(json, now);
        var canonical = PlacementApprovalContract.Canonical(message);

        // 2. Перевірка вхідної скриньки Inbox (точний повтор або конфлікт змісту)
        if (state.Inbox.TryGetValue(message.MessageId, out var previous))
        {
            return previous == canonical
                ? Receipt.Duplicate
                : throw new InvalidDataException("message_conflict");
        }

        var key = (message.CorrelationId, message.Revision);
        if (state.Revisions.ContainsKey(key))
            throw new InvalidDataException("revision_conflict");

        var last = state.Revisions.Keys
            .Where(k => k.CorrelationId == message.CorrelationId)
            .Select(k => k.Revision)
            .DefaultIfEmpty(0)
            .Max();

        if (message.Revision != last + 1)
            throw new InvalidDataException("revision_gap_or_stale");

        if (state.Place.Id.Value != message.PlaceId)
            throw new InvalidDataException("wrong_place");

        var place = AccommodationPlace.Restore(state.Place);
        var employeeId = PlacementApprovalTranslator.EmployeeIdOf(message);
        var approval = PlacementApprovalTranslator.ToLocal(message);
        place.CreateReservation(employeeId, approval.ApprovedPeriod, approval);

        var inbox = new Dictionary<Guid, string>(state.Inbox)
        {
            [message.MessageId] = canonical
        };
        var revisions = new Dictionary<(Guid, long), string>(state.Revisions)
        {
            [key] = canonical
        };
        var next = new ReceiverState(place.ToState(), inbox, revisions, state.AppliedCount + 1);

        if (failBeforeCommit)
            throw new IOException("simulated_receiver_failure");

        state = next;
        return Receipt.Applied;
    }
}
