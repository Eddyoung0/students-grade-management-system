namespace StudentGradeManager.Services;

public enum SessionRouteAccess
{
    Allow,
    RedirectToLogin,
    RedirectToLockScreen,
    RedirectToDashboard
}

public static class SessionRoutePolicy
{
    public static SessionRouteAccess Evaluate(
        IUserSession session,
        bool isAnonymousPage,
        bool isLockScreen)
    {
        if (!session.IsAuthenticated)
        {
            return isAnonymousPage
                ? SessionRouteAccess.Allow
                : SessionRouteAccess.RedirectToLogin;
        }

        if (session.IsLocked)
        {
            return isLockScreen
                ? SessionRouteAccess.Allow
                : SessionRouteAccess.RedirectToLockScreen;
        }

        return isAnonymousPage || isLockScreen
            ? SessionRouteAccess.RedirectToDashboard
            : SessionRouteAccess.Allow;
    }
}
