using System.Text.Json;
using PlacementCoordination.Integration.Outgoing;
using Xunit;

namespace HousingStock.Tests.Integration;

public sealed class PlacementRequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);

    private static PlacementRequest CreateRequest() => new(
        id: Guid.NewGuid(),
        placeId: Guid.NewGuid(),
        employeeId: Guid.NewGuid(),
        startDate: new DateOnly(2026, 6, 10),
        endDate: new DateOnly(2026, 6, 15));

    [Fact]
    public void Approve_CreatesPendingMessage()
    {
        var request = CreateRequest();
        var coordinatorId = Guid.NewGuid();

        request.Approve(coordinatorId, PlacementRequest.AuthorizedRole, Now);

        Assert.Equal("Approved", request.Status);
        Assert.Equal(1, request.Revision);
        Assert.NotNull(request.Pending);
        Assert.Equal(request.ApprovedFact!.EventId, request.Pending!.MessageId);
        Assert.Equal("APPROVED", request.Pending.StateCode);
        Assert.Equal(1, request.Pending.Version);
    }

    [Fact]
    public void PendingJson_ReturnsSameMessage()
    {
        var request = CreateRequest();
        request.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, Now);

        var firstJson = request.PendingJson();
        var secondJson = request.PendingJson();

        var firstDto = JsonSerializer.Deserialize<PlacementApprovalMessage>(firstJson)!;
        var secondDto = JsonSerializer.Deserialize<PlacementApprovalMessage>(secondJson)!;

        Assert.Equal(firstJson, secondJson);
        Assert.Equal(firstDto.MessageId, secondDto.MessageId);
        Assert.Equal(firstDto.ApprovalId, secondDto.ApprovalId);
    }

    [Fact]
    public void Acknowledge_ClearsPending()
    {
        var request = CreateRequest();
        request.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, Now);
        var messageId = request.Pending!.MessageId;

        request.Acknowledge(messageId);

        Assert.Null(request.Pending);
    }

    [Fact]
    public void Acknowledge_WrongId_Throws()
    {
        var request = CreateRequest();
        request.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, Now);
        var originalPending = request.Pending;

        Assert.Throws<InvalidOperationException>(() => request.Acknowledge(Guid.NewGuid()));
        Assert.Same(originalPending, request.Pending);
    }
}
