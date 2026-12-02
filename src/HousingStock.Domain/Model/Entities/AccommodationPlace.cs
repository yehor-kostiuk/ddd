using System;
using System.Collections.Generic;
using System.Text;


using HousingStock.Domain.Model.Events;
using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Domain.Model.Entities;

public sealed class AccommodationPlace
{
    private readonly List<Reservation> _reservations = [];
    private readonly List<IDomainEvent> _domainEvents = [];

    public PlaceId Id { get; }
    public string Code { get; }
    public PlaceStatus Status { get; private set; }
    public string? UnavailableReason { get; private set; }

    public IReadOnlyCollection<Reservation> Reservations => _reservations.AsReadOnly();
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public AccommodationPlace(PlaceId id, string code)
    {
        Id = id ?? throw new DomainException("Ідентифікатор місця не може бути порожнім.");

        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Код або номер місця розміщення є обов'язковим.");

        Code = code.Trim();
        Status = PlaceStatus.Available;
    }

    public AvailabilityResult CheckAvailability(StayPeriod period)
    {
        if (period is null)
            throw new DomainException("Період проживання для перевірки не вказано.");

        if (Status != PlaceStatus.Available)
            return AvailabilityResult.Unavailable(UnavailableReason ?? "Місце тимчасово недоступне для розміщення.");

        if (_reservations.Any(r => r.ConflictsWith(period)))
            return AvailabilityResult.Unavailable("Місце вже заброньоване на перетинний період часу.");

        return AvailabilityResult.Available();
    }

    public Reservation CreateReservation(EmployeeId employeeId, StayPeriod period, PlacementApproval approval)
    {
        if (employeeId is null)
            throw new DomainException("Не вказано ідентифікатор працівника.");

        if (period is null)
            throw new DomainException("Не вказано період проживання.");

        if (approval is null)
            throw new DomainException("Для створення бронювання необхідне підтвердження розміщення.");

        if (approval.PlaceId != Id)
            throw new DomainException("Погодження видане для іншого місця розміщення.");

        if (approval.ApprovedPeriod != period)
            throw new DomainException("Період у погодженні не збігається із запитуваним періодом бронювання.");

        var availability = CheckAvailability(period);
        if (!availability.IsAvailable)
            throw new DomainException(availability.Reason!);

        var reservation = new Reservation(
            ReservationId.New(),
            Id,
            employeeId,
            period,
            approval.ApprovalId);

        _reservations.Add(reservation);
        _domainEvents.Add(new ReservationCreated(
            reservation.Id,
            Id,
            employeeId,
            period,
            DateTimeOffset.UtcNow));

        return reservation;
    }

    public void MarkUnavailable(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Потрібно вказати причину переведення місця у статус недоступного.");

        if (Status == PlaceStatus.Unavailable)
            throw new DomainException("Місце вже має статус недоступного.");

        Status = PlaceStatus.Unavailable;
        UnavailableReason = reason.Trim();

        _domainEvents.Add(new PlaceAvailabilityChanged(
            Id,
            Status,
            UnavailableReason,
            DateTimeOffset.UtcNow));
    }

    public void MarkAvailable()
    {
        if (Status == PlaceStatus.Available)
            throw new DomainException("Місце вже доступне для бронювання.");

        Status = PlaceStatus.Available;
        UnavailableReason = null;

        _domainEvents.Add(new PlaceAvailabilityChanged(
            Id,
            Status,
            null,
            DateTimeOffset.UtcNow));
    }

    public void ClearDomainEvents() => _domainEvents.Clear();

    public AccommodationPlaceState ToState()
    {
        var reservationStates = _reservations
            .Select(r => new ReservationState(r.Id, r.EmployeeId, r.Period, r.ApprovalId))
            .ToList();

        return new AccommodationPlaceState(
            Id,
            Code,
            Status,
            UnavailableReason,
            reservationStates);
    }

    public static AccommodationPlace Restore(AccommodationPlaceState state)
    {
        if (state is null)
            throw new DomainException("Знімок стану місця розміщення не може бути порожнім.");

        if (string.IsNullOrWhiteSpace(state.Code))
            throw new DomainException("Код місця розміщення не може бути порожнім.");

        if (state.Status == PlaceStatus.Unavailable && string.IsNullOrWhiteSpace(state.UnavailableReason))
            throw new DomainException("Недоступне місце повинно мати вказану причину.");

        if (state.Status == PlaceStatus.Available && !string.IsNullOrWhiteSpace(state.UnavailableReason))
            throw new DomainException("Доступне місце не може мати причини блокування.");

        var place = new AccommodationPlace(state.Id, state.Code.Trim())
        {
            Status = state.Status,
            UnavailableReason = state.UnavailableReason?.Trim()
        };

        var seenIds = new HashSet<ReservationId>();
        var restoredReservations = new List<Reservation>();

        foreach (var item in state.Reservations)
        {
            if (!seenIds.Add(item.Id))
                throw new DomainException("У збереженому стані виявлено дублікат ідентифікатора бронювання.");

            if (restoredReservations.Any(existing => existing.Period.OverlapsWith(item.Period)))
                throw new DomainException("У збереженому стані виявлено бронювання з перетином дат.");

            restoredReservations.Add(
                new Reservation(item.Id, state.Id, item.EmployeeId, item.Period, item.ApprovalId));
        }

        place._reservations.AddRange(restoredReservations);

        return place;
    }

}