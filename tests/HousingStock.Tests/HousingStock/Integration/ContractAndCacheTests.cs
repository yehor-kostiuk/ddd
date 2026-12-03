using System.Text.Json;
using System.Text.Json.Nodes;
using HousingStock.Integration.Contracts;
using HousingStock.Integration.Translation;
using HousingStock.Integration.Validation;
using Xunit;

namespace HousingStock.Tests.Integration;

public sealed class ContractAndCacheTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private static PlacementApprovedV1 CreateValidDto(
        Guid? messageId = null,
        Guid? correlationId = null,
        long revision = 1,
        DateTimeOffset? occurredAt = null) => new()
    {
        MessageId = messageId ?? Guid.NewGuid(),
        Version = 1,
        CorrelationId = correlationId ?? Guid.NewGuid(),
        ApprovalId = Guid.NewGuid(),
        PlaceId = Guid.NewGuid(),
        EmployeeId = Guid.NewGuid(),
        StartDate = new DateOnly(2026, 6, 10),
        EndDate = new DateOnly(2026, 6, 15),
        Revision = revision,
        OccurredAtUtc = occurredAt ?? Now.AddMinutes(-5),
        StateCode = "APPROVED"
    };

    [Fact]
    public void ValidMessage_IsTranslatedToLocalFact()
    {
        var dto = CreateValidDto();
        var rawJson = JsonSerializer.Serialize(dto);

        var parsed = PlacementApprovalContract.Parse(rawJson, Now);
        var employeeId = PlacementApprovalTranslator.EmployeeIdOf(parsed);
        var approval = PlacementApprovalTranslator.ToLocal(parsed);

        Assert.Equal(dto.EmployeeId, employeeId.Value);
        Assert.Equal(dto.ApprovalId, approval.ApprovalId);
        Assert.Equal(dto.PlaceId, approval.PlaceId.Value);
        Assert.Equal(dto.StartDate, approval.ApprovedPeriod.StartDate);
        Assert.Equal(dto.EndDate, approval.ApprovedPeriod.EndDate);
    }

    [Theory]
    [InlineData("MessageId")]
    [InlineData("Version")]
    [InlineData("CorrelationId")]
    [InlineData("ApprovalId")]
    [InlineData("PlaceId")]
    [InlineData("EmployeeId")]
    [InlineData("StartDate")]
    [InlineData("EndDate")]
    [InlineData("Revision")]
    [InlineData("OccurredAtUtc")]
    [InlineData("StateCode")]
    public void MissingEachRequiredField_RejectsWithoutCacheMutation(string missingField)
    {
        var cache = new PlacementApprovalCache();
        var node = JsonSerializer.SerializeToNode(CreateValidDto())!.AsObject();
        node.Remove(missingField);
        var brokenJson = node.ToJsonString();

        Assert.Throws<JsonException>(() =>
        {
            var parsed = PlacementApprovalContract.Parse(brokenJson, Now);
            cache.Apply(parsed);
        });

        Assert.Equal(0, cache.Count);
    }

    [Theory]
    [InlineData(2, "APPROVED")]
    [InlineData(1, "REJECTED")]
    [InlineData(1, null)]
    public void InvalidMessage_RejectsWithoutCacheMutation(int version, string? stateCode)
    {
        var cache = new PlacementApprovalCache();
        var node = JsonSerializer.SerializeToNode(CreateValidDto())!.AsObject();
        node["Version"] = version;
        node["StateCode"] = stateCode is null ? null : JsonValue.Create(stateCode);
        var invalidJson = node.ToJsonString();

        Assert.Throws<JsonException>(() =>
        {
            var parsed = PlacementApprovalContract.Parse(invalidJson, Now);
            cache.Apply(parsed);
        });

        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void RepeatedMessage_IsDuplicateWithoutNewEntry()
    {
        var cache = new PlacementApprovalCache();
        var rawJson = JsonSerializer.Serialize(CreateValidDto());

        var firstParsed = PlacementApprovalContract.Parse(rawJson, Now);
        var secondParsed = PlacementApprovalContract.Parse(rawJson, Now);

        var firstOutcome = cache.Apply(firstParsed);
        var secondOutcome = cache.Apply(secondParsed);

        Assert.Equal(CacheApplyOutcome.Applied, firstOutcome);
        Assert.Equal(CacheApplyOutcome.Duplicate, secondOutcome);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void SameMessageId_ChangedContent_IsConflict()
    {
        var cache = new PlacementApprovalCache();
        var sharedMessageId = Guid.NewGuid();
        var sharedCorrelationId = Guid.NewGuid();

        var original = CreateValidDto(messageId: sharedMessageId, correlationId: sharedCorrelationId);
        var tampered = original with { EndDate = new DateOnly(2026, 6, 20) };

        cache.Apply(PlacementApprovalContract.Parse(JsonSerializer.Serialize(original), Now));

        Assert.Throws<InvalidOperationException>(() =>
            cache.Apply(PlacementApprovalContract.Parse(JsonSerializer.Serialize(tampered), Now)));

        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void SameMoment_DifferentOffset_HasSameCanonical()
    {
        var messageId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        var dto = CreateValidDto(messageId: messageId, correlationId: correlationId);

        var utcMoment = new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);
        var kyivMoment = new DateTimeOffset(2026, 6, 1, 13, 0, 0, TimeSpan.FromHours(3));

        var parsedUtc = PlacementApprovalContract.Parse(
            JsonSerializer.Serialize(dto with { OccurredAtUtc = utcMoment }), Now);
        var parsedKyiv = PlacementApprovalContract.Parse(
            JsonSerializer.Serialize(dto with { OccurredAtUtc = kyivMoment }), Now);

        Assert.Equal(
            PlacementApprovalContract.Canonical(parsedUtc),
            PlacementApprovalContract.Canonical(parsedKyiv));
    }
}
