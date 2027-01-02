using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StudentGradeManager.Data;
using StudentGradeManager.Models;

namespace StudentGradeManager.Services;

public enum LoginStatus
{
    Success,
    InvalidInput,
    InvalidCredentials,
    InactiveAccount,
    DatabaseUnavailable
}

public sealed record LoginResult(
    LoginStatus Status,
    int? UserId = null,
    string? Username = null,
    bool HasRecoveryCode = false,
    bool HasPinConfigured = false);

public interface IAuthenticationService
{
    Task<LoginResult> LoginAsync(string username, string password);
}

public sealed class AuthenticationService(
    IDbContextFactory<AppDbContext> contextFactory,
    IPasswordHashingService passwordHashingService,
    ILogger<AuthenticationService> logger) : IAuthenticationService
{
    public async Task<LoginResult> LoginAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return new LoginResult(LoginStatus.InvalidInput);
        }

        try
        {
            await using var context = await contextFactory.CreateDbContextAsync();
            var normalizedUsername = username.Trim();
            var user = await context.Users.SingleOrDefaultAsync(
                candidate => candidate.Username == normalizedUsername);

            if (user is null)
            {
                return new LoginResult(LoginStatus.InvalidCredentials);
            }

            var passwordMatches = await Task.Run(
                () => passwordHashingService.VerifyPassword(password, user.PasswordHash, user.PasswordSalt));

            if (!passwordMatches)
            {
                return new LoginResult(LoginStatus.InvalidCredentials);
            }

            if (!user.IsActive)
            {
                return new LoginResult(LoginStatus.InactiveAccount);
            }

            return new LoginResult(
                LoginStatus.Success,
                user.Id,
                user.Username,
                user.HasRecoveryCode,
                user.IsPinConfigured);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "A database error occurred while authenticating a user.");
            return new LoginResult(LoginStatus.DatabaseUnavailable);
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "A database error occurred while authenticating a user.");
            return new LoginResult(LoginStatus.DatabaseUnavailable);
        }
    }
}
