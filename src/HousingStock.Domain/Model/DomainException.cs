namespace HousingStock.Domain.Model;

public sealed class DomainException(string message) : Exception(message);
