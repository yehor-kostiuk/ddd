namespace HousingStock.Application.ReadModels;

public sealed class PlaceOccupancyProjector
{
    private Dictionary<Guid, PlaceSummaryImage> _rows = [];

    public IReadOnlyCollection<PlaceSummaryImage> Rows => _rows.Values;

    public void Apply(PlaceSummaryImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        if (image.Revision < 0)
            throw new ArgumentOutOfRangeException(nameof(image), "Ревізія образу не може бути від'ємною.");

        if (_rows.TryGetValue(image.PlaceId, out var existing))
        {
            if (image.Revision < existing.Revision)
                return;

            if (image.Revision == existing.Revision)
            {
                if (image != existing)
                    throw new InvalidDataException("revision_conflict");

                return;
            }
        }

        _rows[image.PlaceId] = image;
    }

    public void Rebuild(IEnumerable<PlaceSummaryImage> currentImages)
    {
        ArgumentNullException.ThrowIfNull(currentImages);

        var next = new PlaceOccupancyProjector();
        foreach (var image in currentImages)
        {
            next.Apply(image);
        }

        _rows = next._rows;
    }
}
