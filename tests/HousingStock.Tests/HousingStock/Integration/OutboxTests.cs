using HousingStock.Infrastructure.Messaging.Outbox;
using PlacementCoordination.Integration.Outgoing;
using Xunit;

namespace HousingStock.Tests.Integration;

public sealed class OutboxTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 10, 1, 9, 30, 0, TimeSpan.Zero);

    private static PlacementRequest CreatePendingRequest() =>
        new(
            id: Guid.NewGuid(),
            placeId: Guid.NewGuid(),
            employeeId: Guid.NewGuid(),
            startDate: new DateOnly(2026, 10, 10),
            endDate: new DateOnly(2026, 10, 15));

    [Fact]
    public void Approve_SavesStatusAndOutboxTogether()
    {
        var sender = new PlacementSender(CreatePendingRequest());

        sender.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, FixedNow);

        Assert.Equal("Approved", sender.State.Status);
        Assert.NotNull(sender.State.Outbox);
        Assert.NotEqual(Guid.Empty, sender.State.Outbox!.MessageId);
        Assert.False(sender.State.Outbox.Sent);
    }

    [Fact]
    public void FailureBeforeCommit_LeavesSenderUnchanged()
    {
        var sender = new PlacementSender(CreatePendingRequest());

        Assert.Throws<IOException>(() =>
            sender.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, FixedNow, failBeforeCommit: true));

        Assert.Equal("PendingApproval", sender.State.Status);
        Assert.Null(sender.State.Outbox);
    }

    [Fact]
    public void LostAcknowledgement_KeepsOutboxUnsent_RetrySendsSameMessage()
    {
        var sender = new PlacementSender(CreatePendingRequest());
        sender.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, FixedNow);

        var sentPayloads = new List<string>();

        Assert.Throws<IOException>(() =>
            sender.Deliver(json => sentPayloads.Add(json), loseAcknowledgement: true));

        Assert.False(sender.State.Outbox!.Sent);
        Assert.Single(sentPayloads);

        sender.Deliver(json => sentPayloads.Add(json));

        Assert.True(sender.State.Outbox.Sent);
        Assert.Equal(2, sentPayloads.Count);
        Assert.Equal(sentPayloads[0], sentPayloads[1]);
    }

    [Fact]
    public void DeliveredMessage_IsNotSentAgain()
    {
        var sender = new PlacementSender(CreatePendingRequest());
        sender.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, FixedNow);

        var sendCount = 0;
        sender.Deliver(_ => sendCount++);
        sender.Deliver(_ => sendCount++);

        Assert.True(sender.State.Outbox!.Sent);
        Assert.Equal(1, sendCount);
    }
}
