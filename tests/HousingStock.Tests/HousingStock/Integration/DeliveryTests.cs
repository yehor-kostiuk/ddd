using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;
using HousingStock.Infrastructure.Messaging.Inbox;
using HousingStock.Infrastructure.Messaging.Outbox;
using PlacementCoordination.Integration.Outgoing;
using Xunit;

namespace HousingStock.Tests.Integration;

public sealed class DeliveryTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 10, 1, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void PlacementApproved_Delivered_AppliesOnceAndMarksSent()
    {
        var placeId = new PlaceId(Guid.NewGuid());
        var place = new AccommodationPlace(placeId, "B-202");

        var request = new PlacementRequest(
            id: Guid.NewGuid(),
            placeId: placeId.Value,
            employeeId: Guid.NewGuid(),
            startDate: new DateOnly(2026, 11, 1),
            endDate: new DateOnly(2026, 11, 5));

        var sender = new PlacementSender(request);
        var receiver = new PlacementReceiver(place);

        sender.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, FixedNow);
        sender.Deliver(json => receiver.Handle(json, FixedNow));

        Assert.True(sender.State.Outbox!.Sent);
        Assert.Equal(1, receiver.State.AppliedCount);
        Assert.Single(receiver.State.Place.Reservations);
        Assert.True(receiver.State.Inbox.ContainsKey(sender.State.Outbox.MessageId));
    }

    [Fact]
    public void PlacementApproved_DeliveredTwice_AppliesOnce()
    {
        var placeId = new PlaceId(Guid.NewGuid());
        var place = new AccommodationPlace(placeId, "B-203");

        var request = new PlacementRequest(
            id: Guid.NewGuid(),
            placeId: placeId.Value,
            employeeId: Guid.NewGuid(),
            startDate: new DateOnly(2026, 11, 10),
            endDate: new DateOnly(2026, 11, 14));

        var sender = new PlacementSender(request);
        var receiver = new PlacementReceiver(place);

        sender.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, FixedNow);

        Assert.Throws<IOException>(() =>
            sender.Deliver(json => receiver.Handle(json, FixedNow), loseAcknowledgement: true));

        Assert.Equal(1, receiver.State.AppliedCount);
        Assert.Single(receiver.State.Place.Reservations);
        Assert.False(sender.State.Outbox!.Sent);

        sender.Deliver(json => receiver.Handle(json, FixedNow));

        Assert.True(sender.State.Outbox.Sent);
        Assert.Equal(1, receiver.State.AppliedCount);
        Assert.Single(receiver.State.Place.Reservations);
        Assert.Single(receiver.State.Inbox);
    }
}
