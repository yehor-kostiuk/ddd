using HousingStock.Application.Queries;
using HousingStock.Application.ReadModels;
using HousingStock.Domain.Model.Entities;
using HousingStock.Domain.Model.ValueObjects;
using Xunit;

namespace HousingStock.Tests.HousingStock.ReadModels;

public sealed class ProjectionTests
{
    [Fact]
    public void Projection_FollowsPlaceLifecycle_WithLagIdempotencyConflictAndRebuild()
    {
        var placeId = new PlaceId(Guid.NewGuid());
        var place = new AccommodationPlace(placeId, "A-101");

        var projector = new PlaceOccupancyProjector();
        var queries = new PlaceOccupancyQueries(projector);

        var rev1 = PlaceSummaryImage.FromState(place.ToState(), revision: 1);
        projector.Apply(rev1);

        var initialRow = Assert.Single(queries.GetAll());
        Assert.Equal("Available", initialRow.Status);
        Assert.Equal(0, initialRow.ReservationsCount);

        var employeeId = new EmployeeId(Guid.NewGuid());
        var period = new StayPeriod(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 15));
        var approvalId = Guid.NewGuid();
        var approval = new PlacementApproval(approvalId, placeId, period);

        place.CreateReservation(employeeId, period, approval);

        var laggedRow = Assert.Single(queries.GetAll());
        Assert.Equal(0, laggedRow.ReservationsCount);

        var rev2 = PlaceSummaryImage.FromState(place.ToState(), revision: 2);
        projector.Apply(rev2);
        projector.Apply(rev2);
        projector.Apply(rev1);

        var bookedRow = Assert.Single(queries.GetAll());
        Assert.Equal(2, bookedRow.Revision);
        Assert.Equal(1, bookedRow.ReservationsCount);
        Assert.Equal(employeeId.Value, bookedRow.LastEmployeeId);
        Assert.Equal(approvalId, bookedRow.LastApprovalId);

        place.MarkUnavailable("Плановий ремонт");
        var rev3 = PlaceSummaryImage.FromState(place.ToState(), revision: 3);
        projector.Apply(rev3);

        Assert.Empty(queries.GetAvailable());
        var unavailableRow = Assert.Single(queries.GetAll("Unavailable"));
        Assert.Equal("Плановий ремонт", unavailableRow.UnavailableReason);

        var conflictingRev3 = rev3 with { Status = "Available", UnavailableReason = null };
        var ex = Assert.Throws<InvalidDataException>(() => projector.Apply(conflictingRev3));
        Assert.Equal("revision_conflict", ex.Message);

        var rebuiltProjector = new PlaceOccupancyProjector();
        var rebuiltQueries = new PlaceOccupancyQueries(rebuiltProjector);

        rebuiltProjector.Rebuild([rev3]);

        var rebuiltRow = Assert.Single(rebuiltQueries.GetAll());
        Assert.Equal(rev3, rebuiltRow);
        Assert.Equal(PlaceStatus.Unavailable, place.Status);
    }

    [Fact]
    public void Rebuild_WhenSnapshotBatchHasConflict_LeavesCurrentProjectionUnchanged()
    {
        var place = new AccommodationPlace(new PlaceId(Guid.NewGuid()), "B-202");
        var validImage = PlaceSummaryImage.FromState(place.ToState(), revision: 1);

        var projector = new PlaceOccupancyProjector();
        projector.Apply(validImage);

        var conflictingImage = validImage with { Code = "B-999" };

        Assert.Throws<InvalidDataException>(() =>
            projector.Rebuild([validImage, conflictingImage]));

        var currentRow = Assert.Single(projector.Rows);
        Assert.Equal("B-202", currentRow.Code);
    }
}
