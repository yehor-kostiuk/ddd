using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Domain.Model.Entities;

public sealed record ReservationState(
    ReservationId Id,
    EmployeeId EmployeeId,
    StayPeriod Period,
    Guid ApprovalId);

public sealed record AccommodationPlaceState(
    PlaceId Id,
    string Code,
    PlaceStatus Status,
    string? UnavailableReason,
    IReadOnlyList<ReservationState> Reservations);
