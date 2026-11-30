using System;
using System.Collections.Generic;
using System.Text;

namespace HousingStock.Domain.Model.Events;

public interface IDomainEvent
{
    DateTimeOffset OccurredOn { get; }
}