using System;
using System.Collections.Generic;
using System.Text;


using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Domain.Model.Events;

public sealed record ReservationCreated(
    ReservationId ReservationId,
    PlaceId PlaceId,
    EmployeeId EmployeeId,
    StayPeriod Period,
    DateTimeOffset OccurredOn) : IDomainEvent;