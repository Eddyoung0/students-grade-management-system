namespace StudentGradeManager.Services;

public enum SessionRouteAccess
{
    Allow,
    RedirectToLogin,
    RedirectToLockScreen,
    RedirectToRecoverySetup,
    RedirectToDashboard
}

public static class SessionRoutePolicy
{
    public static SessionRouteAccess Evaluate(
        IUserSession session,
        bool isAnonymousPage,
        bool isLockScreen,
        bool isRecoverySetupPage)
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

        if (session.RequiresRecoverySetup)
        {
            return isRecoverySetupPage
                ? SessionRouteAccess.Allow
                : SessionRouteAccess.RedirectToRecoverySetup;
        }

        return isAnonymousPage || isLockScreen
            ? SessionRouteAccess.RedirectToDashboard
            : SessionRouteAccess.Allow;
    }
}
