using HousingStock.Application.Ports;
using HousingStock.Domain.Model;
using HousingStock.Domain.Model.ValueObjects;

namespace HousingStock.Application.Services;

public sealed class BookingService
{
    private readonly IAccommodationPlaceRepository _repository;
    private readonly IPlacementApprovalPort _approvalPort;
    private readonly IUnitOfWork _unitOfWork;

    public BookingService(
        IAccommodationPlaceRepository repository,
        IPlacementApprovalPort approvalPort,
        IUnitOfWork unitOfWork)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _approvalPort = approvalPort ?? throw new ArgumentNullException(nameof(approvalPort));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public async Task BookPlaceAsync(
        PlaceId placeId,
        EmployeeId employeeId,
        StayPeriod period,
        Guid approvalId,
        CancellationToken cancellationToken = default)
    {
        var loaded = await _repository.FindAsync(placeId, cancellationToken)
            ?? throw new DomainException($"Місце розміщення з ідентифікатором {placeId} не знайдено.");

        var approval = await _approvalPort.FindApprovalAsync(approvalId, cancellationToken)
            ?? throw new DomainException($"Погодження з ідентифікатором {approvalId} не знайдено.");

        loaded.Aggregate.CreateReservation(employeeId, period, approval);

        _repository.Stage(loaded.Aggregate, loaded.Revision);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task BookFromIntegrationAsync<TMessage>(
        string rawJson,
        DateTimeOffset now,
        Func<string, DateTimeOffset, TMessage> parse,
        Func<TMessage, EmployeeId> employeeIdOf,
        Func<TMessage, PlacementApproval> toLocal,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parse);
        ArgumentNullException.ThrowIfNull(employeeIdOf);
        ArgumentNullException.ThrowIfNull(toLocal);

        var message = parse(rawJson, now);
        var employeeId = employeeIdOf(message);
        var approval = toLocal(message);

        var loaded = await _repository.FindAsync(approval.PlaceId, cancellationToken)
            ?? throw new DomainException($"Місце розміщення з ідентифікатором {approval.PlaceId} не знайдено.");

        loaded.Aggregate.CreateReservation(employeeId, approval.ApprovedPeriod, approval);

        _repository.Stage(loaded.Aggregate, loaded.Revision);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}