namespace StudentGradeManager.Services;

public interface ILogoutService
{
    bool Logout(bool confirmed);
}

public sealed class LogoutService(IUserSession userSession) : ILogoutService
{
    public bool Logout(bool confirmed)
    {
        if (!confirmed || !userSession.IsAuthenticated)
        {
            return false;
        }

        userSession.SignOut();
        return true;
    }
}
