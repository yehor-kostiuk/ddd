using System;
using System.Collections.Generic;
using System.Text;


using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Domain.Model.Entities;

public sealed class Reservation
{
    public ReservationId Id { get; }
    public PlaceId PlaceId { get; }
    public EmployeeId EmployeeId { get; }
    public StayPeriod Period { get; }
    public Guid ApprovalId { get; }

    internal Reservation(
        ReservationId id,
        PlaceId placeId,
        EmployeeId employeeId,
        StayPeriod period,
        Guid approvalId)
    {
        Id = id;
        PlaceId = placeId;
        EmployeeId = employeeId;
        Period = period;
        ApprovalId = approvalId;
    }

    internal bool ConflictsWith(StayPeriod otherPeriod) => Period.OverlapsWith(otherPeriod);
}