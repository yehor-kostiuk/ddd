using HousingStock.Domain.Model;
using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.Events;
using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Tests.HousingStock.Domain;

public sealed class AccommodationPlaceTests
{
    [Fact]
    public void AccommodationPlace_StatusChange_PreservesPlaceIdentity()
    {
        var originalId = PlaceId.New();
        var place = new AccommodationPlace(originalId, "Кімната 204-А");

        place.MarkUnavailable("Плановий ремонт");
        place.MarkAvailable();

        Assert.Equal(originalId, place.Id);
        Assert.Equal(PlaceStatus.Available, place.Status);
    }

    [Fact]
    public void CreateReservation_ValidApprovalAndAvailablePlace_AddsReservationAndRaisesEvent()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 101");
        var employeeId = EmployeeId.New();
        var period = new StayPeriod(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 5));
        var approval = new PlacementApproval(Guid.NewGuid(), place.Id, period);

        var reservation = place.CreateReservation(employeeId, period, approval);

        Assert.Single(place.Reservations);
        Assert.Equal(employeeId, reservation.EmployeeId);
        Assert.Equal(period, reservation.Period);

        var domainEvent = Assert.Single(place.DomainEvents);
        var createdEvent = Assert.IsType<ReservationCreated>(domainEvent);
        Assert.Equal(reservation.Id, createdEvent.ReservationId);
        Assert.Equal(place.Id, createdEvent.PlaceId);
    }

    [Fact]
    public void CreateReservation_AdjacentPeriods_Succeeds()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 102");
        var firstPeriod = new StayPeriod(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 5));
        var secondPeriod = new StayPeriod(new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 10));

        place.CreateReservation(
            EmployeeId.New(),
            firstPeriod,
            new PlacementApproval(Guid.NewGuid(), place.Id, firstPeriod));

        place.CreateReservation(
            EmployeeId.New(),
            secondPeriod,
            new PlacementApproval(Guid.NewGuid(), place.Id, secondPeriod));

        Assert.Equal(2, place.Reservations.Count);
        Assert.Equal(2, place.DomainEvents.Count);
    }

    [Fact]
    public void CreateReservation_OverlappingPeriod_ThrowsAndLeavesStateUnchanged()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 103");
        var initialPeriod = new StayPeriod(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 5));
        place.CreateReservation(
            EmployeeId.New(),
            initialPeriod,
            new PlacementApproval(Guid.NewGuid(), place.Id, initialPeriod));
        place.ClearDomainEvents();

        var conflictingPeriod = new StayPeriod(new DateOnly(2026, 6, 4), new DateOnly(2026, 6, 8));
        var conflictingApproval = new PlacementApproval(Guid.NewGuid(), place.Id, conflictingPeriod);

        Assert.Throws<DomainException>(() =>
            place.CreateReservation(EmployeeId.New(), conflictingPeriod, conflictingApproval));

        Assert.Single(place.Reservations);
        Assert.Empty(place.DomainEvents);
    }

    [Fact]
    public void CreateReservation_WhenPlaceUnavailable_ThrowsAndLeavesStateUnchanged()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 104");
        place.MarkUnavailable("Санітарна обробка");
        place.ClearDomainEvents();

        var period = new StayPeriod(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 5));
        var approval = new PlacementApproval(Guid.NewGuid(), place.Id, period);

        Assert.Throws<DomainException>(() =>
            place.CreateReservation(EmployeeId.New(), period, approval));

        Assert.Empty(place.Reservations);
        Assert.Empty(place.DomainEvents);
        Assert.Equal(PlaceStatus.Unavailable, place.Status);
    }

    [Fact]
    public void CreateReservation_ApprovalForDifferentPlace_ThrowsAndLeavesStateUnchanged()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 105");
        var anotherPlaceId = PlaceId.New();
        var period = new StayPeriod(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 5));
        var wrongApproval = new PlacementApproval(Guid.NewGuid(), anotherPlaceId, period);

        Assert.Throws<DomainException>(() =>
            place.CreateReservation(EmployeeId.New(), period, wrongApproval));

        Assert.Empty(place.Reservations);
        Assert.Empty(place.DomainEvents);
    }

    [Fact]
    public void CreateReservation_ApprovalWithMismatchedPeriod_ThrowsAndLeavesStateUnchanged()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 106");
        var requestedPeriod = new StayPeriod(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 5));
        var approvedPeriod = new StayPeriod(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 3));
        var approval = new PlacementApproval(Guid.NewGuid(), place.Id, approvedPeriod);

        Assert.Throws<DomainException>(() =>
            place.CreateReservation(EmployeeId.New(), requestedPeriod, approval));

        Assert.Empty(place.Reservations);
        Assert.Empty(place.DomainEvents);
    }

    [Fact]
    public void MarkUnavailableAndAvailable_ValidTransitions_UpdatesStatusAndRaisesEvents()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 107");

        place.MarkUnavailable("Заміна меблів");
        Assert.Equal(PlaceStatus.Unavailable, place.Status);
        Assert.Equal("Заміна меблів", place.UnavailableReason);

        var unavailableEvent = Assert.IsType<PlaceAvailabilityChanged>(Assert.Single(place.DomainEvents));
        Assert.Equal(PlaceStatus.Unavailable, unavailableEvent.NewStatus);

        place.ClearDomainEvents();
        place.MarkAvailable();

        Assert.Equal(PlaceStatus.Available, place.Status);
        Assert.Null(place.UnavailableReason);

        var availableEvent = Assert.IsType<PlaceAvailabilityChanged>(Assert.Single(place.DomainEvents));
        Assert.Equal(PlaceStatus.Available, availableEvent.NewStatus);
    }

    [Fact]
    public void MarkUnavailable_WhenAlreadyUnavailable_ThrowsDomainException()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 108");
        place.MarkUnavailable("Ремонт");
        place.ClearDomainEvents();

        Assert.Throws<DomainException>(() => place.MarkUnavailable("Повторне блокування"));
        Assert.Empty(place.DomainEvents);
    }

    [Fact]
    public void MarkAvailable_WhenAlreadyAvailable_ThrowsDomainException()
    {
        var place = new AccommodationPlace(PlaceId.New(), "Кімната 109");

        Assert.Throws<DomainException>(() => place.MarkAvailable());
        Assert.Empty(place.DomainEvents);
    }
}
