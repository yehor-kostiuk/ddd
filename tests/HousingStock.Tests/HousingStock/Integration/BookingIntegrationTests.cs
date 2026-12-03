using HousingStock.Application.Ports;
using HousingStock.Application.Services;
using HousingStock.Domain.Model;
using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;
using HousingStock.Infrastructure.Persistence;
using HousingStock.Integration.Translation;
using HousingStock.Integration.Validation;
using PlacementCoordination.Integration.Outgoing;
using Xunit;

namespace HousingStock.Tests.Integration;

public sealed class BookingIntegrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private static AccommodationPlace CreatePlace(PlaceId placeId) =>
        new(placeId, "A-101");

    [Fact]
    public async Task ApprovedPlacement_CreatesReservation_AndSavesOnce()
    {
        var placeId = new PlaceId(Guid.NewGuid());
        var session = new MemorySession(CreatePlace(placeId));
        var service = new BookingService(session, new UnusedApprovalPort(), session);

        var request = new PlacementRequest(
            id: Guid.NewGuid(),
            placeId: placeId.Value,
            employeeId: Guid.NewGuid(),
            startDate: new DateOnly(2026, 6, 10),
            endDate: new DateOnly(2026, 6, 15));
        request.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, Now.AddMinutes(-5));
        var rawJson = request.PendingJson();

        await service.BookFromIntegrationAsync(
            rawJson,
            Now,
            PlacementApprovalContract.Parse,
            PlacementApprovalTranslator.EmployeeIdOf,
            PlacementApprovalTranslator.ToLocal);

        var loaded = await session.FindAsync(placeId);
        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Revision);
        Assert.Single(loaded.Aggregate.Reservations);
    }

    [Fact]
    public async Task OverlappingReservation_IsRefused_AndNothingChanges()
    {
        var placeId = new PlaceId(Guid.NewGuid());
        var session = new MemorySession(CreatePlace(placeId));
        var service = new BookingService(session, new UnusedApprovalPort(), session);

        var firstRequest = new PlacementRequest(
            Guid.NewGuid(), placeId.Value, Guid.NewGuid(),
            new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 15));
        firstRequest.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, Now.AddMinutes(-10));

        await service.BookFromIntegrationAsync(
            firstRequest.PendingJson(),
            Now,
            PlacementApprovalContract.Parse,
            PlacementApprovalTranslator.EmployeeIdOf,
            PlacementApprovalTranslator.ToLocal);

        var conflictingRequest = new PlacementRequest(
            Guid.NewGuid(), placeId.Value, Guid.NewGuid(),
            new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 16));
        conflictingRequest.Approve(Guid.NewGuid(), PlacementRequest.AuthorizedRole, Now.AddMinutes(-5));

        await Assert.ThrowsAsync<DomainException>(() =>
            service.BookFromIntegrationAsync(
                conflictingRequest.PendingJson(),
                Now,
                PlacementApprovalContract.Parse,
                PlacementApprovalTranslator.EmployeeIdOf,
                PlacementApprovalTranslator.ToLocal));

        var loaded = await session.FindAsync(placeId);
        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Revision);
        Assert.Single(loaded.Aggregate.Reservations);
    }

    private sealed class UnusedApprovalPort : IPlacementApprovalPort
    {
        public Task<PlacementApproval?> FindApprovalAsync(Guid approvalId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PlacementApproval?>(null);
    }
}
