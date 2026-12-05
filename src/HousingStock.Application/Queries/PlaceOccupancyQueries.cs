using HousingStock.Application.ReadModels;

namespace HousingStock.Application.Queries;

public sealed class PlaceOccupancyQueries
{
    private readonly PlaceOccupancyProjector _projector;

    public PlaceOccupancyQueries(PlaceOccupancyProjector projector)
    {
        _projector = projector ?? throw new ArgumentNullException(nameof(projector));
    }

    public IReadOnlyList<PlaceSummaryImage> GetAll(string? status = null)
    {
        return _projector.Rows
            .Where(row => status is null || string.Equals(row.Status, status, StringComparison.OrdinalIgnoreCase))
            .OrderBy(row => row.Code)
            .ThenBy(row => row.PlaceId)
            .ToArray();
    }

    public IReadOnlyList<PlaceSummaryImage> GetAvailable() => GetAll("Available");

    public PlaceSummaryImage? GetById(Guid placeId) =>
        _projector.Rows.FirstOrDefault(row => row.PlaceId == placeId);
}
