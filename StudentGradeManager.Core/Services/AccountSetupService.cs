using System.Data.Common;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StudentGradeManager.Data;
using StudentGradeManager.Models;

namespace StudentGradeManager.Services;

public enum AccountSetupStatus
{
    Created,
    AlreadyConfigured,
    InvalidInput,
    WeakPassword,
    DatabaseUnavailable
}

public sealed record AccountSetupResult(
    AccountSetupStatus Status,
    string? RecoveryCode = null,
    IReadOnlyList<string>? PasswordValidationErrors = null);

public interface IAccountSetupService
{
    Task<bool> HasUsersAsync();
    Task<AccountSetupResult> CreateInitialAccountAsync(string username, string password);
}

public sealed class AccountSetupService(
    IDbContextFactory<AppDbContext> contextFactory,
    IPasswordHashingService passwordHashingService,
    IRecoveryCodeGenerator recoveryCodeGenerator,
    ILogger<AccountSetupService> logger) : IAccountSetupService
{
    public async Task<bool> HasUsersAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.Users.AnyAsync();
    }

    public async Task<AccountSetupResult> CreateInitialAccountAsync(string username, string password)
    {
        var normalizedUsername = username?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedUsername)
            || normalizedUsername.Length > 100
            || string.IsNullOrEmpty(password))
        {
            return new AccountSetupResult(AccountSetupStatus.InvalidInput);
        }

        var validationErrors = PasswordValidator.Validate(password);
        if (validationErrors.Count > 0)
        {
            return new AccountSetupResult(
                AccountSetupStatus.WeakPassword,
                PasswordValidationErrors: validationErrors);
        }

        try
        {
            await using var context = await contextFactory.CreateDbContextAsync();
            if (await context.Users.AnyAsync())
            {
                return new AccountSetupResult(AccountSetupStatus.AlreadyConfigured);
            }

            var passwordHash = await Task.Run(() => passwordHashingService.HashPassword(password));
            var recoveryCode = recoveryCodeGenerator.Generate();
            var recoveryCodeHash = await Task.Run(
                () => passwordHashingService.HashPassword(recoveryCode));
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            if (await context.Users.AnyAsync())
            {
                return new AccountSetupResult(AccountSetupStatus.AlreadyConfigured);
            }

            var user = new User
            {
                Username = normalizedUsername,
                PasswordHash = passwordHash.Hash,
                PasswordSalt = passwordHash.Salt,
                RecoveryCodeHash = recoveryCodeHash.Hash,
                RecoveryCodeSalt = recoveryCodeHash.Salt,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new AccountSetupResult(AccountSetupStatus.Created, recoveryCode);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "A database error occurred while creating the initial account.");
            return new AccountSetupResult(AccountSetupStatus.DatabaseUnavailable);
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "A database error occurred while creating the initial account.");
            return new AccountSetupResult(AccountSetupStatus.DatabaseUnavailable);
        }
    }
}
