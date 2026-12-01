using HousingStock.Application.Ports;
using HousingStock.Application.Services;
using HousingStock.Domain.Model;
using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;
using Xunit;

namespace HousingStock.Tests.HousingStock.Application;

public sealed class BookingServiceTests
{
    [Fact]
    public async Task BookPlaceAsync_ValidRequest_StagesAndSavesChanges()
    {
        var placeId = PlaceId.New();
        var employeeId = EmployeeId.New();
        var period = new StayPeriod(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 15));
        var approvalId = Guid.NewGuid();

        var place = new AccommodationPlace(placeId, "A-101");
        var approval = CreateApproval(approvalId, placeId, employeeId, period);

        var spyRepo = new SpyRepositoryAndUnitOfWork(place, revision: 1);
        var approvalPort = new FakeApprovalPort(approval);
        var service = new BookingService(spyRepo, approvalPort, spyRepo);

        await service.BookPlaceAsync(placeId, employeeId, period, approvalId);

        Assert.True(spyRepo.StageCalled);
        Assert.True(spyRepo.SaveCalled);
        Assert.Single(place.Reservations);
    }

    [Fact]
    public async Task BookPlaceAsync_PlaceUnavailable_ThrowsDomainException_AndDoesNotSave()
    {
        var placeId = PlaceId.New();
        var employeeId = EmployeeId.New();
        var period = new StayPeriod(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 15));
        var approvalId = Guid.NewGuid();

        var place = new AccommodationPlace(placeId, "A-102");
        place.MarkUnavailable("Плановий ремонт");
        place.ClearDomainEvents();

        var approval = CreateApproval(approvalId, placeId, employeeId, period);

        var spyRepo = new SpyRepositoryAndUnitOfWork(place, revision: 1);
        var approvalPort = new FakeApprovalPort(approval);
        var service = new BookingService(spyRepo, approvalPort, spyRepo);

        await Assert.ThrowsAsync<DomainException>(() =>
            service.BookPlaceAsync(placeId, employeeId, period, approvalId));

        Assert.False(spyRepo.StageCalled);
        Assert.False(spyRepo.SaveCalled);
        Assert.Empty(place.Reservations);
        Assert.Empty(place.DomainEvents);
    }

    [Fact]
    public async Task BookPlaceAsync_TechnicalFailureOnSave_PropagatesException()
    {
        var placeId = PlaceId.New();
        var employeeId = EmployeeId.New();
        var period = new StayPeriod(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 15));
        var approvalId = Guid.NewGuid();

        var place = new AccommodationPlace(placeId, "A-103");
        var approval = CreateApproval(approvalId, placeId, employeeId, period);

        var spyRepo = new SpyRepositoryAndUnitOfWork(place, revision: 1)
        {
            ThrowOnSave = true
        };
        var approvalPort = new FakeApprovalPort(approval);
        var service = new BookingService(spyRepo, approvalPort, spyRepo);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.BookPlaceAsync(placeId, employeeId, period, approvalId));

        Assert.True(spyRepo.StageCalled);
    }

    private static PlacementApproval CreateApproval(
        Guid approvalId, PlaceId placeId, EmployeeId employeeId, StayPeriod period)
        => new(approvalId, placeId, period);

    private sealed class FakeApprovalPort(PlacementApproval? approval) : IPlacementApprovalPort
    {
        public Task<PlacementApproval?> FindApprovalAsync(Guid approvalId, CancellationToken cancellationToken = default)
            => Task.FromResult(approval is not null && approval.ApprovalId == approvalId ? approval : null);
    }

    private sealed class SpyRepositoryAndUnitOfWork(AccommodationPlace place, long revision)
        : IAccommodationPlaceRepository, IUnitOfWork
    {
        public bool StageCalled { get; private set; }
        public bool SaveCalled { get; private set; }
        public bool ThrowOnSave { get; init; }

        public Task<LoadedPlace?> FindAsync(PlaceId placeId, CancellationToken cancellationToken = default)
            => Task.FromResult<LoadedPlace?>(place.Id == placeId ? new LoadedPlace(place, revision) : null);

        public void Stage(AccommodationPlace aggregate, long expectedRevision)
            => StageCalled = true;

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (ThrowOnSave)
                throw new InvalidOperationException("Імітація збою запису.");

            SaveCalled = true;
            return Task.CompletedTask;
        }
    }
}
