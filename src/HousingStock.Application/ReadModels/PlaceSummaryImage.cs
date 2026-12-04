using HousingStock.Domain.Model.Entities;

namespace HousingStock.Application.ReadModels;

public sealed record PlaceSummaryImage(
    Guid PlaceId,
    string Code,
    long Revision,
    string Status,
    string? UnavailableReason,
    int ReservationsCount,
    Guid? LastEmployeeId,
    Guid? LastApprovalId)
{
    public static PlaceSummaryImage FromState(AccommodationPlaceState state, long revision)
    {
        ArgumentNullException.ThrowIfNull(state);

        var lastReservation = state.Reservations.LastOrDefault();

        return new PlaceSummaryImage(
            PlaceId: state.Id.Value,
            Code: state.Code,
            Revision: revision,
            Status: state.Status.ToString(),
            UnavailableReason: state.UnavailableReason,
            ReservationsCount: state.Reservations.Count,
            LastEmployeeId: lastReservation?.EmployeeId.Value,
            LastApprovalId: lastReservation?.ApprovalId);
    }
}
