using System.Text.Json;
using System.Text.Json.Serialization;
using HousingStock.Integration.Contracts;

namespace HousingStock.Integration.Validation;

public static class PlacementApprovalContract
{
    private static readonly string[] RequiredFields =
    [
        "MessageId", "Version", "CorrelationId", "ApprovalId", "PlaceId",
        "EmployeeId", "StartDate", "EndDate", "Revision", "OccurredAtUtc", "StateCode"
    ];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static PlacementApprovedV1 Parse(string json, DateTimeOffset now)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException("Очікується JSON-об'єкт.");

        var propertyNames = document.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
        if (propertyNames.Length != RequiredFields.Length ||
            propertyNames.Distinct().Count() != propertyNames.Length ||
            RequiredFields.Any(field =>
                !document.RootElement.TryGetProperty(field, out var value) ||
                value.ValueKind == JsonValueKind.Null))
        {
            throw new JsonException("Відсутнє обов'язкове поле, виявлено дублікат або значення null.");
        }

        var message = JsonSerializer.Deserialize<PlacementApprovedV1>(json, SerializerOptions)
            ?? throw new JsonException("Не вдалося десеріалізувати повідомлення.");

        if (message.Version != 1 ||
            message.Revision <= 0 ||
            message.StateCode != "APPROVED" ||
            message.CorrelationId == Guid.Empty ||
            message.MessageId == Guid.Empty ||
            message.ApprovalId == Guid.Empty ||
            message.PlaceId == Guid.Empty ||
            message.EmployeeId == Guid.Empty ||
            message.StartDate == default ||
            message.EndDate == default ||
            message.StartDate >= message.EndDate ||
            message.OccurredAtUtc == default ||
            message.OccurredAtUtc > now)
        {
            throw new JsonException("Порушено семантичні умови контракту PlacementApprovedV1.");
        }

        return message with
        {
            OccurredAtUtc = message.OccurredAtUtc.ToUniversalTime()
        };
    }

    public static string Canonical(PlacementApprovedV1 normalizedMessage) =>
        JsonSerializer.Serialize(normalizedMessage);
}
