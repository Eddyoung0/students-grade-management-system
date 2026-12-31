namespace StudentGradeManager.Services;

public interface IUserSession
{
    bool IsAuthenticated { get; }
    bool IsLocked { get; }
    int? UserId { get; }
    string? Username { get; }
    void SignIn(int userId, string username);
    bool Lock();
    bool Unlock(int verifiedUserId);
    void SignOut();
}

public sealed class UserSession : IUserSession
{
    private bool _isLocked;

    public bool IsAuthenticated => UserId.HasValue && !string.IsNullOrWhiteSpace(Username);
    public bool IsLocked => IsAuthenticated && _isLocked;
    public int? UserId { get; private set; }
    public string? Username { get; private set; }

    public void SignIn(int userId, string username)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);

        UserId = userId;
        Username = username.Trim();
        _isLocked = false;
    }

    public bool Lock()
    {
        if (!IsAuthenticated)
        {
            return false;
        }

        _isLocked = true;
        return true;
    }

    public bool Unlock(int verifiedUserId)
    {
        if (!IsLocked || UserId != verifiedUserId)
        {
            return false;
        }

        _isLocked = false;
        return true;
    }

    public void SignOut()
    {
        UserId = null;
        Username = null;
        _isLocked = false;
    }
}
