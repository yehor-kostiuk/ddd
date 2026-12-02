using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Application.Ports;

public sealed record LoadedPlace(AccommodationPlace Aggregate, long Revision);

public interface IAccommodationPlaceRepository
{
    Task<LoadedPlace?> FindAsync(PlaceId placeId, CancellationToken cancellationToken = default);
    void Stage(AccommodationPlace place, long expectedRevision);
}

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IPlacementApprovalPort
{
    Task<PlacementApproval?> FindApprovalAsync(Guid approvalId, CancellationToken cancellationToken = default);
}
