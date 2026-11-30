using System;
using System.Collections.Generic;
using System.Text;


using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Domain.Model.Events;

public sealed record PlaceAvailabilityChanged(
    PlaceId PlaceId,
    PlaceStatus NewStatus,
    string? Reason,
    DateTimeOffset OccurredOn) : IDomainEvent;