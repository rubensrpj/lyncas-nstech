namespace Nstech.Shared.Core.Results;

public sealed class ConcurrencyConflictException(Exception innerException)
    : Exception("A concurrent operation modified the persisted resource.", innerException);
