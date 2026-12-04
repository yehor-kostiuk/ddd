using HousingStock.Integration.Contracts;

namespace HousingStock.Integration.Validation;

public enum CacheApplyOutcome
{
    Applied,
    Duplicate
}

public sealed class PlacementApprovalCache
{
    private readonly Dictionary<Guid, (string CanonicalJson, Guid CorrelationId, long Revision)> _byMessageId = new();
    private readonly Dictionary<Guid, long> _lastRevisionByCorrelation = new();

    public int Count => _byMessageId.Count;

    public CacheApplyOutcome Apply(PlacementApprovedV1 normalizedMessage)
    {
        ArgumentNullException.ThrowIfNull(normalizedMessage);

        var canonical = PlacementApprovalContract.Canonical(normalizedMessage); 

        if (_byMessageId.TryGetValue(normalizedMessage.MessageId, out var existing))
        {
            if (existing.CanonicalJson == canonical)
                return CacheApplyOutcome.Duplicate;

            throw new InvalidOperationException(
                $"Конфлікт повідомлення {normalizedMessage.MessageId}: зміст відрізняється від раніше збереженого.");
        }

        _lastRevisionByCorrelation.TryGetValue(normalizedMessage.CorrelationId, out var lastRevision);

        if (normalizedMessage.Revision <= lastRevision)
            throw new InvalidOperationException(
                $"Повторна або застаріла ревізія {normalizedMessage.Revision} для заявки {normalizedMessage.CorrelationId}.");

        if (normalizedMessage.Revision != lastRevision + 1)
            throw new InvalidOperationException(
                $"Очікувалася ревізія {lastRevision + 1} для заявки {normalizedMessage.CorrelationId}, але отримано {normalizedMessage.Revision}.");

        _byMessageId[normalizedMessage.MessageId] = (canonical, normalizedMessage.CorrelationId, normalizedMessage.Revision);
        _lastRevisionByCorrelation[normalizedMessage.CorrelationId] = normalizedMessage.Revision;

        return CacheApplyOutcome.Applied;
    }
}
