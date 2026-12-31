namespace StudentGradeManager.Services;

public interface IUserSession
{
    bool IsAuthenticated { get; }
    string? Username { get; }
    void SignIn(int userId, string username);
}

public sealed class UserSession : IUserSession
{
    public bool IsAuthenticated { get; private set; }
    public int? UserId { get; private set; }
    public string? Username { get; private set; }

    public void SignIn(int userId, string username)
    {
        UserId = userId;
        Username = username;
        IsAuthenticated = true;
    }
}
