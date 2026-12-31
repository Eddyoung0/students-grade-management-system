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
    DatabaseUnavailable
}

public interface IAccountSetupService
{
    Task<bool> HasUsersAsync();
    Task<AccountSetupStatus> CreateInitialAccountAsync(string username, string password);
}

public sealed class AccountSetupService(
    IDbContextFactory<AppDbContext> contextFactory,
    IPasswordHashingService passwordHashingService,
    ILogger<AccountSetupService> logger) : IAccountSetupService
{
    public async Task<bool> HasUsersAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.Users.AnyAsync();
    }

    public async Task<AccountSetupStatus> CreateInitialAccountAsync(string username, string password)
    {
        var normalizedUsername = username?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedUsername)
            || normalizedUsername.Length > 100
            || string.IsNullOrEmpty(password))
        {
            return AccountSetupStatus.InvalidInput;
        }

        try
        {
            await using var context = await contextFactory.CreateDbContextAsync();
            if (await context.Users.AnyAsync())
            {
                return AccountSetupStatus.AlreadyConfigured;
            }

            var passwordHash = await Task.Run(() => passwordHashingService.HashPassword(password));
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            if (await context.Users.AnyAsync())
            {
                return AccountSetupStatus.AlreadyConfigured;
            }

            var user = new User
            {
                Username = normalizedUsername,
                PasswordHash = passwordHash.Hash,
                PasswordSalt = passwordHash.Salt,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return AccountSetupStatus.Created;
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "A database error occurred while creating the initial account.");
            return AccountSetupStatus.DatabaseUnavailable;
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "A database error occurred while creating the initial account.");
            return AccountSetupStatus.DatabaseUnavailable;
        }
    }
}
