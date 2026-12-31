namespace StudentGradeManager.Services;

public enum UnlockStatus
{
    Success,
    InvalidInput,
    IncorrectPassword,
    DatabaseUnavailable,
    SessionUnavailable
}

public sealed record UnlockResult(UnlockStatus Status);

public interface IApplicationUnlockService
{
    Task<UnlockResult> UnlockAsync(string password);
}

public sealed class ApplicationUnlockService(
    IUserSession userSession,
    IAuthenticationService authenticationService) : IApplicationUnlockService
{
    public async Task<UnlockResult> UnlockAsync(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return new UnlockResult(UnlockStatus.InvalidInput);
        }

        if (!userSession.IsAuthenticated || !userSession.IsLocked
            || userSession.UserId is not int sessionUserId
            || string.IsNullOrWhiteSpace(userSession.Username))
        {
            return new UnlockResult(UnlockStatus.SessionUnavailable);
        }

        var result = await authenticationService.LoginAsync(userSession.Username, password);
        if (result.Status == LoginStatus.Success)
        {
            return result.UserId == sessionUserId && userSession.Unlock(sessionUserId)
                ? new UnlockResult(UnlockStatus.Success)
                : new UnlockResult(UnlockStatus.SessionUnavailable);
        }

        return result.Status switch
        {
            LoginStatus.InvalidInput => new UnlockResult(UnlockStatus.InvalidInput),
            LoginStatus.DatabaseUnavailable => new UnlockResult(UnlockStatus.DatabaseUnavailable),
            _ => new UnlockResult(UnlockStatus.IncorrectPassword)
        };
    }
}
