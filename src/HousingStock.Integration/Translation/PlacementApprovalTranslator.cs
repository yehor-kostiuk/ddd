using HousingStock.Domain.Model.ValueObjects;
using HousingStock.Integration.Contracts;

namespace HousingStock.Integration.Translation;

public static class PlacementApprovalTranslator
{
    public static EmployeeId EmployeeIdOf(PlacementApprovedV1 message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new EmployeeId(message.EmployeeId);
    }

    public static PlacementApproval ToLocal(PlacementApprovedV1 message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var placeId = new PlaceId(message.PlaceId);
        var period = new StayPeriod(message.StartDate, message.EndDate);
        return new PlacementApproval(message.ApprovalId, placeId, period);
    }
}
