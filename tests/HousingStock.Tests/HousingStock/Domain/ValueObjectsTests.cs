using HousingStock.Domain.Model;
using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Tests.HousingStock.Domain;

public sealed class ValueObjectsTests
{
    [Fact]
    public void StayPeriod_ValidDates_CreatesPeriod()
    {
        var start = new DateOnly(2026, 5, 10);
        var end = new DateOnly(2026, 5, 15);

        var period = new StayPeriod(start, end);

        Assert.Equal(start, period.StartDate);
        Assert.Equal(end, period.EndDate);
    }

    [Fact]
    public void StayPeriod_EqualDates_ThrowsDomainException()
    {
        var date = new DateOnly(2026, 5, 10);

        Assert.Throws<DomainException>(() => new StayPeriod(date, date));
    }

    [Fact]
    public void StayPeriod_EndBeforeStart_ThrowsDomainException()
    {
        var start = new DateOnly(2026, 5, 15);
        var end = new DateOnly(2026, 5, 10);

        Assert.Throws<DomainException>(() => new StayPeriod(start, end));
    }

    [Fact]
    public void StayPeriod_SameDates_AreEqual()
    {
        var first = new StayPeriod(new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 15));
        var second = new StayPeriod(new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 15));

        Assert.Equal(first, second);
    }

    [Fact]
    public void StayPeriod_OverlapsWith_DetectsConflictAndAllowsAdjacent()
    {
        var existing = new StayPeriod(new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 15));
        var overlapping = new StayPeriod(new DateOnly(2026, 5, 14), new DateOnly(2026, 5, 18));
        var adjacent = new StayPeriod(new DateOnly(2026, 5, 15), new DateOnly(2026, 5, 18));

        Assert.True(existing.OverlapsWith(overlapping));
        Assert.False(existing.OverlapsWith(adjacent));
    }

    [Fact]
    public void TypedIds_EmptyGuid_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => new PlaceId(Guid.Empty));
        Assert.Throws<DomainException>(() => new ReservationId(Guid.Empty));
        Assert.Throws<DomainException>(() => new EmployeeId(Guid.Empty));
    }

    [Fact]
    public void TypedIds_SameGuid_AreEqual()
    {
        var rawId = Guid.NewGuid();

        Assert.Equal(new PlaceId(rawId), new PlaceId(rawId));
        Assert.Equal(new ReservationId(rawId), new ReservationId(rawId));
        Assert.Equal(new EmployeeId(rawId), new EmployeeId(rawId));
    }

    [Fact]
    public void PlacementApproval_EmptyApprovalId_ThrowsDomainException()
    {
        var placeId = PlaceId.New();
        var period = new StayPeriod(new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 15));

        Assert.Throws<DomainException>(() => new PlacementApproval(Guid.Empty, placeId, period));
    }
}
