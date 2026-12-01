using HousingStock.Application.Ports;
using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Infrastructure.Persistence;

public sealed class MemorySession : IAccommodationPlaceRepository, IUnitOfWork
{
    private readonly Dictionary<PlaceId, (AccommodationPlaceState State, long Revision)> _storage = new();
    private (AccommodationPlaceState State, long ExpectedRevision)? _staged;

    public bool FailNextSave { get; set; }

    public MemorySession()
    {
    }

    public MemorySession(AccommodationPlace initialPlace)
    {
        Seed(initialPlace);
    }

    public void Seed(AccommodationPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        _storage[place.Id] = (place.ToState(), 1);
        _staged = null;
    }

    public Task<LoadedPlace?> FindAsync(PlaceId placeId, CancellationToken cancellationToken = default)
    {
        if (!_storage.TryGetValue(placeId, out var entry))
            return Task.FromResult<LoadedPlace?>(null);

        var restored = AccommodationPlace.Restore(entry.State);
        return Task.FromResult<LoadedPlace?>(new LoadedPlace(restored, entry.Revision));
    }

    public void Stage(AccommodationPlace place, long expectedRevision)
    {
        ArgumentNullException.ThrowIfNull(place);
        _staged = (place.ToState(), expectedRevision);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (_staged is null)
            return Task.CompletedTask;

        var (stateToSave, expectedRevision) = _staged.Value;

        if (FailNextSave)
        {
            FailNextSave = false;
            _staged = null;
            throw new InvalidOperationException("Технічна помилка сховища під час фіксації змін.");
        }

        if (!_storage.TryGetValue(stateToSave.Id, out var current))
        {
            _staged = null;
            throw new InvalidOperationException($"Запис для місця {stateToSave.Id} не знайдено у сховищі.");
        }

        if (current.Revision != expectedRevision)
        {
            _staged = null;
            throw new InvalidOperationException(
                $"Конфлікт ревізій: очікувалася версія {expectedRevision}, але актуальна — {current.Revision}.");
        }

        _storage[stateToSave.Id] = (stateToSave, current.Revision + 1);
        _staged = null;

        return Task.CompletedTask;
    }
}
