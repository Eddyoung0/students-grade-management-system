namespace StudentGradeManager.Services;

public enum UnlockStatus
{
    Success,
    InvalidInput,
    InvalidPin,
    IncorrectPin,
    TemporarilyLocked,
    PinNotConfigured,
    SecureStorageUnavailable,
    DatabaseUnavailable,
    SessionUnavailable
}

public sealed record UnlockResult(
    UnlockStatus Status,
    int? AttemptsRemaining = null,
    DateTime? LockedUntilUtc = null);

public interface IApplicationUnlockService
{
    Task<UnlockResult> UnlockAsync(string pin);
}

public sealed class ApplicationUnlockService(IPinService pinService) : IApplicationUnlockService
{
    public async Task<UnlockResult> UnlockAsync(string pin)
    {
        var result = await pinService.VerifyAndUnlockAsync(pin);
        return result.Status switch
        {
            PinStatus.Success => new UnlockResult(UnlockStatus.Success),
            PinStatus.InvalidInput => new UnlockResult(UnlockStatus.InvalidInput),
            PinStatus.InvalidPin => new UnlockResult(UnlockStatus.InvalidPin),
            PinStatus.IncorrectPin => new UnlockResult(UnlockStatus.IncorrectPin, result.AttemptsRemaining),
            PinStatus.TemporarilyLocked => new UnlockResult(
                UnlockStatus.TemporarilyLocked,
                LockedUntilUtc: result.LockedUntilUtc),
            PinStatus.PinNotConfigured => new UnlockResult(UnlockStatus.PinNotConfigured),
            PinStatus.SecureStorageUnavailable => new UnlockResult(UnlockStatus.SecureStorageUnavailable),
            PinStatus.DatabaseUnavailable => new UnlockResult(UnlockStatus.DatabaseUnavailable),
            _ => new UnlockResult(UnlockStatus.SessionUnavailable)
        };
    }
}
