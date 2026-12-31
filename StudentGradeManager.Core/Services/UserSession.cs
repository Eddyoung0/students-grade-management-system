namespace StudentGradeManager.Services;

public interface IUserSession
{
    bool IsAuthenticated { get; }
    bool IsLocked { get; }
    bool RequiresRecoverySetup { get; }
    bool HasPinConfigured { get; }
    int? UserId { get; }
    string? Username { get; }
    void SignIn(int userId, string username, bool hasRecoveryCode, bool hasPinConfigured);
    void CompleteRecoverySetup();
    void MarkPinConfigured();
    bool Lock();
    bool Unlock(int verifiedUserId);
    void SignOut();
}

public sealed class UserSession : IUserSession
{
    private bool _isLocked;

    public bool IsAuthenticated => UserId.HasValue && !string.IsNullOrWhiteSpace(Username);
    public bool IsLocked => IsAuthenticated && _isLocked;
    public bool RequiresRecoverySetup { get; private set; }
    public bool HasPinConfigured { get; private set; }
    public int? UserId { get; private set; }
    public string? Username { get; private set; }

    public void SignIn(int userId, string username, bool hasRecoveryCode, bool hasPinConfigured)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);

        UserId = userId;
        Username = username.Trim();
        RequiresRecoverySetup = !hasRecoveryCode;
        HasPinConfigured = hasPinConfigured;
        _isLocked = false;
    }

    public void CompleteRecoverySetup() => RequiresRecoverySetup = false;

    public void MarkPinConfigured() => HasPinConfigured = true;

    public bool Lock()
    {
        if (!IsAuthenticated || !HasPinConfigured)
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
        RequiresRecoverySetup = false;
        HasPinConfigured = false;
        _isLocked = false;
    }
}
