using HousingStock.Application.Ports;
using HousingStock.Application.Services;
using HousingStock.Domain.Model;
using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;
using HousingStock.Infrastructure.Persistence;
using Xunit;

namespace HousingStock.Tests.HousingStock.Integration;

public sealed class StorageTests
{
    [Fact]
    public async Task Save_ThenRestore_ReturnsNewInstanceWithSameState_AndNoNewEvents()
    {
        var placeId = PlaceId.New();
        var employeeId = EmployeeId.New();
        var period = new StayPeriod(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 5));
        var approvalId = Guid.NewGuid();

        var original = new AccommodationPlace(placeId, "B-201");
        var session = new MemorySession(original);
        var approval = new PlacementApproval(approvalId, placeId, period);
        var service = new BookingService(session, new SingleApprovalPort(approvalId, approval), session);

        await service.BookPlaceAsync(placeId, employeeId, period, approvalId);

        var reloaded = await session.FindAsync(placeId);

        Assert.NotNull(reloaded);
        Assert.Equal(2, reloaded.Revision);
        Assert.NotSame(original, reloaded.Aggregate);
        Assert.Equal(original.Id, reloaded.Aggregate.Id);
        Assert.Equal(original.Code, reloaded.Aggregate.Code);
        Assert.Single(reloaded.Aggregate.Reservations);
        Assert.Empty(reloaded.Aggregate.DomainEvents);
    }

    [Fact]
    public async Task RestoredPlace_CanExecuteNextCommand_AndIncrementRevision()
    {
        var placeId = PlaceId.New();
        var emp1 = EmployeeId.New();
        var emp2 = EmployeeId.New();
        var period1 = new StayPeriod(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 5));
        var period2 = new StayPeriod(new DateOnly(2026, 7, 5), new DateOnly(2026, 7, 10));
        var appId1 = Guid.NewGuid();
        var appId2 = Guid.NewGuid();

        var place = new AccommodationPlace(placeId, "B-202");
        var session = new MemorySession(place);

        var app1 = new PlacementApproval(appId1, placeId, period1);
        var app2 = new PlacementApproval(appId2, placeId, period2);

        var service1 = new BookingService(session, new SingleApprovalPort(appId1, app1), session);
        await service1.BookPlaceAsync(placeId, emp1, period1, appId1);

        var service2 = new BookingService(session, new SingleApprovalPort(appId2, app2), session);
        await service2.BookPlaceAsync(placeId, emp2, period2, appId2);

        var finalLoaded = await session.FindAsync(placeId);
        Assert.NotNull(finalLoaded);
        Assert.Equal(3, finalLoaded.Revision);
        Assert.Equal(2, finalLoaded.Aggregate.Reservations.Count);
    }

    [Fact]
    public void Restore_InconsistentSavedState_ThrowsDomainException()
    {
        var invalidState = new AccommodationPlaceState(
            PlaceId.New(),
            "B-203",
            PlaceStatus.Unavailable,
            UnavailableReason: null,
            Reservations: Array.Empty<ReservationState>());

        Assert.Throws<DomainException>(() => AccommodationPlace.Restore(invalidState));
    }

    [Fact]
    public async Task SaveChangesAsync_WhenRevisionConflictOccurs_ThrowsInvalidOperationException()
    {
        var placeId = PlaceId.New();
        var place = new AccommodationPlace(placeId, "B-204");
        var session = new MemorySession(place);

        var copy1 = (await session.FindAsync(placeId))!;
        var copy2 = (await session.FindAsync(placeId))!;

        copy1.Aggregate.MarkUnavailable("Прибирання");
        session.Stage(copy1.Aggregate, copy1.Revision);
        await session.SaveChangesAsync();

        copy2.Aggregate.MarkUnavailable("Ремонт");
        session.Stage(copy2.Aggregate, copy2.Revision);

        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SaveChangesAsync());
    }

    [Fact]
    public async Task SaveChangesAsync_WhenFailNextSaveIsSet_ThrowsAndPreservesPreviousState()
    {
        var placeId = PlaceId.New();
        var employeeId = EmployeeId.New();
        var period = new StayPeriod(new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 5));
        var approvalId = Guid.NewGuid();

        var place = new AccommodationPlace(placeId, "B-205");
        var session = new MemorySession(place)
        {
            FailNextSave = true
        };

        var approval = new PlacementApproval(approvalId, placeId, period);
        var service = new BookingService(session, new SingleApprovalPort(approvalId, approval), session);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.BookPlaceAsync(placeId, employeeId, period, approvalId));

        var afterFailure = await session.FindAsync(placeId);
        Assert.NotNull(afterFailure);
        Assert.Equal(1, afterFailure.Revision);
        Assert.Empty(afterFailure.Aggregate.Reservations);
        Assert.Empty(afterFailure.Aggregate.DomainEvents);
    }

    [Fact]
    public async Task RetryAfterTechnicalFailure_ReloadingConfirmedState_Succeeds()
    {
        var placeId = PlaceId.New();
        var employeeId = EmployeeId.New();
        var period = new StayPeriod(new DateOnly(2026, 8, 10), new DateOnly(2026, 8, 15));
        var approvalId = Guid.NewGuid();

        var place = new AccommodationPlace(placeId, "B-206");
        var session = new MemorySession(place)
        {
            FailNextSave = true
        };

        var approval = new PlacementApproval(approvalId, placeId, period);
        var service = new BookingService(session, new SingleApprovalPort(approvalId, approval), session);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.BookPlaceAsync(placeId, employeeId, period, approvalId));

        await service.BookPlaceAsync(placeId, employeeId, period, approvalId);

        var reloaded = await session.FindAsync(placeId);
        Assert.NotNull(reloaded);
        Assert.Equal(2, reloaded.Revision);
        Assert.Single(reloaded.Aggregate.Reservations);
    }

    private sealed class SingleApprovalPort(Guid expectedId, PlacementApproval approval) : IPlacementApprovalPort
    {
        public Task<PlacementApproval?> FindApprovalAsync(Guid approvalId, CancellationToken cancellationToken = default)
            => Task.FromResult<PlacementApproval?>(approvalId == expectedId ? approval : null);
    }
}
