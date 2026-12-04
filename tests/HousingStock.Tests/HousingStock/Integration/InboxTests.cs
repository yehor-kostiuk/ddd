using System.Text.Json.Nodes;
using HousingStock.Domain.Model;
using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;
using HousingStock.Infrastructure.Messaging.Inbox;
using HousingStock.Infrastructure.Messaging.Outbox;
using PlacementCoordination.Integration.Outgoing;
using Xunit;

namespace HousingStock.Tests.Integration;

public sealed class InboxTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 10, 1, 9, 30, 0, TimeSpan.Zero);

    private static (AccommodationPlace Place, string Json, Guid MessageId) CreateApprovedMessage()
    {
        var placeId = new PlaceId(Guid.NewGuid());
        var place = new AccommodationPlace(placeId, "A-101");

        var request = new PlacementRequest(
            id: Guid.NewGuid(),
            placeId: placeId.Value,
            employeeId: Guid.NewGuid(),
            startDate: new DateOnly(2026, 10, 10),
            endDate: new DateOnly(2026, 10, 15));

        var sender = new PlacementSender(request);
        sender.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, FixedNow);

        return (place, sender.State.Outbox!.Json, sender.State.Outbox.MessageId);
    }

    [Fact]
    public void Handle_AppliesNewMessageAndSavesInboxTogether()
    {
        var (place, json, messageId) = CreateApprovedMessage();
        var receiver = new PlacementReceiver(place);

        var receipt = receiver.Handle(json, FixedNow);

        Assert.Equal(Receipt.Applied, receipt);
        Assert.Equal(1, receiver.State.AppliedCount);
        Assert.Single(receiver.State.Place.Reservations);
        Assert.True(receiver.State.Inbox.ContainsKey(messageId));
    }

    [Fact]
    public void DuplicateMessage_AppliesOnce_AndLeavesInboxUnchanged()
    {
        var (place, json, messageId) = CreateApprovedMessage();
        var receiver = new PlacementReceiver(place);

        Assert.Equal(Receipt.Applied, receiver.Handle(json, FixedNow));
        Assert.Equal(Receipt.Duplicate, receiver.Handle(json, FixedNow));

        Assert.Equal(1, receiver.State.AppliedCount);
        Assert.Single(receiver.State.Place.Reservations);
        Assert.Single(receiver.State.Inbox);
        Assert.True(receiver.State.Inbox.ContainsKey(messageId));
    }

    [Fact]
    public void FailureBeforeCommit_LeavesPlaceAndInboxUnchanged()
    {
        var (place, json, _) = CreateApprovedMessage();
        var receiver = new PlacementReceiver(place);

        Assert.Throws<IOException>(() =>
            receiver.Handle(json, FixedNow, failBeforeCommit: true));

        Assert.Equal(0, receiver.State.AppliedCount);
        Assert.Empty(receiver.State.Inbox);
        Assert.Empty(receiver.State.Place.Reservations);
    }

    [Fact]
    public void ChangedPayload_DoesNotChangeReceiverState()
    {
        var (place, json, messageId) = CreateApprovedMessage();
        var receiver = new PlacementReceiver(place);

        Assert.Equal(Receipt.Applied, receiver.Handle(json, FixedNow));
        var before = receiver.State;

        var node = JsonNode.Parse(json)!.AsObject();
        node["EndDate"] = "2026-10-16";
        var tamperedJson = node.ToJsonString();

        Assert.Throws<InvalidDataException>(() =>
            receiver.Handle(tamperedJson, FixedNow));

        var after = receiver.State;
        Assert.Equal(before.AppliedCount, after.AppliedCount);
        Assert.Equal(before.Place.Reservations.Count, after.Place.Reservations.Count);
        Assert.Equal(before.Inbox.Count, after.Inbox.Count);
        Assert.Equal(before.Inbox[messageId], after.Inbox[messageId]);
        Assert.Equal(before.Revisions.Count, after.Revisions.Count);
    }

    [Fact]
    public void UnavailablePlace_RefusesWithoutInboxMutation()
    {
        var (place, json, _) = CreateApprovedMessage();
        place.MarkUnavailable("Плановий ремонт");
        var receiver = new PlacementReceiver(place);

        Assert.Throws<DomainException>(() =>
            receiver.Handle(json, FixedNow));

        Assert.Equal(0, receiver.State.AppliedCount);
        Assert.Empty(receiver.State.Inbox);
    }
}
