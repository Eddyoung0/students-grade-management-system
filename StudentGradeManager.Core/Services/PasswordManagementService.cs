using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StudentGradeManager.Data;
using StudentGradeManager.Models;

namespace StudentGradeManager.Services;

public enum PasswordManagementStatus
{
    Success,
    InvalidInput,
    WeakPassword,
    PasswordMismatch,
    IncorrectCurrentPassword,
    PasswordReused,
    RecoveryNotAvailable,
    SessionUnavailable,
    DatabaseUnavailable
}

public sealed record PasswordManagementResult(
    PasswordManagementStatus Status,
    IReadOnlyList<string>? PasswordValidationErrors = null,
    string? RecoveryCode = null);

public interface IPasswordManagementService
{
    Task<PasswordManagementResult> ChangePasswordAsync(
        int userId,
        string currentPassword,
        string newPassword,
        string confirmPassword);

    Task<PasswordManagementResult> SetupRecoveryCodeAsync(int userId, string currentPassword);

    Task<PasswordManagementResult> ResetPasswordAsync(
        string username,
        string recoveryCode,
        string newPassword,
        string confirmPassword);
}

public sealed class PasswordManagementService(
    IDbContextFactory<AppDbContext> contextFactory,
    IPasswordHashingService passwordHashingService,
    IRecoveryCodeGenerator recoveryCodeGenerator,
    ILogger<PasswordManagementService> logger) : IPasswordManagementService
{
    private const int MaximumRecoveryAttempts = 5;
    private static readonly TimeSpan RecoveryLockDuration = TimeSpan.FromMinutes(15);

    private readonly SemaphoreSlim _recoveryGate = new(1, 1);
    private readonly Lazy<Task<PasswordHashResult>> _dummyRecoveryHash = new(
        () => Task.Run(() => passwordHashingService.HashPassword(
            Convert.ToHexString(RandomNumberGenerator.GetBytes(24)))),
        LazyThreadSafetyMode.ExecutionAndPublication);

    public async Task<PasswordManagementResult> ChangePasswordAsync(
        int userId,
        string currentPassword,
        string newPassword,
        string confirmPassword)
    {
        if (userId <= 0)
        {
            return new PasswordManagementResult(PasswordManagementStatus.InvalidInput);
        }

        var validation = ValidateNewPasswordInputs(newPassword, confirmPassword);
        if (validation is not null)
        {
            return validation;
        }

        if (string.IsNullOrEmpty(currentPassword))
        {
            return new PasswordManagementResult(PasswordManagementStatus.InvalidInput);
        }

        try
        {
            await using var context = await contextFactory.CreateDbContextAsync();
            var user = await context.Users.SingleOrDefaultAsync(candidate => candidate.Id == userId);
            if (user is null || !user.IsActive)
            {
                return new PasswordManagementResult(PasswordManagementStatus.SessionUnavailable);
            }

            if (!await VerifyPasswordAsync(currentPassword, user.PasswordHash, user.PasswordSalt))
            {
                return new PasswordManagementResult(PasswordManagementStatus.IncorrectCurrentPassword);
            }

            if (await VerifyPasswordAsync(newPassword, user.PasswordHash, user.PasswordSalt))
            {
                return new PasswordManagementResult(PasswordManagementStatus.PasswordReused);
            }

            var newPasswordHash = await HashPasswordAsync(newPassword);
            await using var transaction =
                await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            user.PasswordHash = newPasswordHash.Hash;
            user.PasswordSalt = newPasswordHash.Salt;
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new PasswordManagementResult(PasswordManagementStatus.Success);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "A database error occurred while changing a password.");
            return new PasswordManagementResult(PasswordManagementStatus.DatabaseUnavailable);
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "A database error occurred while changing a password.");
            return new PasswordManagementResult(PasswordManagementStatus.DatabaseUnavailable);
        }
    }

    public async Task<PasswordManagementResult> SetupRecoveryCodeAsync(
        int userId,
        string currentPassword)
    {
        if (userId <= 0 || string.IsNullOrEmpty(currentPassword))
        {
            return new PasswordManagementResult(PasswordManagementStatus.InvalidInput);
        }

        try
        {
            await using var context = await contextFactory.CreateDbContextAsync();
            var user = await context.Users.SingleOrDefaultAsync(candidate => candidate.Id == userId);
            if (user is null || !user.IsActive)
            {
                return new PasswordManagementResult(PasswordManagementStatus.SessionUnavailable);
            }

            if (!await VerifyPasswordAsync(currentPassword, user.PasswordHash, user.PasswordSalt))
            {
                return new PasswordManagementResult(PasswordManagementStatus.IncorrectCurrentPassword);
            }

            var recoveryCode = recoveryCodeGenerator.Generate();
            var recoveryHash = await HashPasswordAsync(recoveryCode);
            await using var transaction =
                await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            user.RecoveryCodeHash = recoveryHash.Hash;
            user.RecoveryCodeSalt = recoveryHash.Salt;
            user.RecoveryFailedAttempts = 0;
            user.RecoveryLockedUntilUtc = null;
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new PasswordManagementResult(
                PasswordManagementStatus.Success,
                RecoveryCode: recoveryCode);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "A database error occurred while setting up a recovery code.");
            return new PasswordManagementResult(PasswordManagementStatus.DatabaseUnavailable);
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "A database error occurred while setting up a recovery code.");
            return new PasswordManagementResult(PasswordManagementStatus.DatabaseUnavailable);
        }
    }

    public async Task<PasswordManagementResult> ResetPasswordAsync(
        string username,
        string recoveryCode,
        string newPassword,
        string confirmPassword)
    {
        var validation = ValidateNewPasswordInputs(newPassword, confirmPassword);
        if (validation is not null)
        {
            return validation;
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(recoveryCode))
        {
            return new PasswordManagementResult(PasswordManagementStatus.InvalidInput);
        }

        await _recoveryGate.WaitAsync();
        try
        {
            return await ResetPasswordCoreAsync(username.Trim(), recoveryCode, newPassword);
        }
        finally
        {
            _recoveryGate.Release();
        }
    }

    private async Task<PasswordManagementResult> ResetPasswordCoreAsync(
        string username,
        string recoveryCode,
        string newPassword)
    {
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync();
            var user = await context.Users.SingleOrDefaultAsync(candidate => candidate.Username == username);
            if (user is null)
            {
                await VerifyDummyRecoveryCodeAsync(recoveryCode);
                return new PasswordManagementResult(PasswordManagementStatus.RecoveryNotAvailable);
            }

            await using var transaction =
                await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var now = DateTime.UtcNow;
            if (user.RecoveryLockedUntilUtc > now)
            {
                return new PasswordManagementResult(PasswordManagementStatus.RecoveryNotAvailable);
            }

            if (user.RecoveryLockedUntilUtc.HasValue)
            {
                user.RecoveryLockedUntilUtc = null;
                user.RecoveryFailedAttempts = 0;
            }

            var codeMatches = await VerifyRecoveryCodeAsync(user, recoveryCode);

            if (!codeMatches || !user.IsActive)
            {
                user.RecoveryFailedAttempts = Math.Min(
                    user.RecoveryFailedAttempts + 1,
                    MaximumRecoveryAttempts);
                if (user.RecoveryFailedAttempts >= MaximumRecoveryAttempts)
                {
                    user.RecoveryLockedUntilUtc = now.Add(RecoveryLockDuration);
                }

                await context.SaveChangesAsync();
                await transaction.CommitAsync();
                return new PasswordManagementResult(PasswordManagementStatus.RecoveryNotAvailable);
            }

            if (await VerifyPasswordAsync(newPassword, user.PasswordHash, user.PasswordSalt))
            {
                return new PasswordManagementResult(PasswordManagementStatus.PasswordReused);
            }

            var newPasswordHash = await HashPasswordAsync(newPassword);
            var rotatedRecoveryCode = recoveryCodeGenerator.Generate();
            var rotatedRecoveryHash = await HashPasswordAsync(rotatedRecoveryCode);

            user.PasswordHash = newPasswordHash.Hash;
            user.PasswordSalt = newPasswordHash.Salt;
            user.RecoveryCodeHash = rotatedRecoveryHash.Hash;
            user.RecoveryCodeSalt = rotatedRecoveryHash.Salt;
            user.RecoveryFailedAttempts = 0;
            user.RecoveryLockedUntilUtc = null;

            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new PasswordManagementResult(
                PasswordManagementStatus.Success,
                RecoveryCode: rotatedRecoveryCode);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "A database error occurred while resetting a password.");
            return new PasswordManagementResult(PasswordManagementStatus.DatabaseUnavailable);
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "A database error occurred while resetting a password.");
            return new PasswordManagementResult(PasswordManagementStatus.DatabaseUnavailable);
        }
    }

    private static PasswordManagementResult? ValidateNewPasswordInputs(
        string newPassword,
        string confirmPassword)
    {
        if (string.IsNullOrEmpty(newPassword) || string.IsNullOrEmpty(confirmPassword))
        {
            return new PasswordManagementResult(PasswordManagementStatus.InvalidInput);
        }

        var validationErrors = PasswordValidator.Validate(newPassword);
        if (validationErrors.Count > 0)
        {
            return new PasswordManagementResult(
                PasswordManagementStatus.WeakPassword,
                PasswordValidationErrors: validationErrors);
        }

        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            return new PasswordManagementResult(PasswordManagementStatus.PasswordMismatch);
        }

        return null;
    }

    private Task<PasswordHashResult> HashPasswordAsync(string password) =>
        Task.Run(() => passwordHashingService.HashPassword(password));

    private Task<bool> VerifyPasswordAsync(string password, byte[] hash, byte[] salt) =>
        Task.Run(() => passwordHashingService.VerifyPassword(password, hash, salt));

    private Task<bool> VerifyRecoveryCodeAsync(User user, string recoveryCode)
    {
        var normalizedCode = RecoveryCodeGenerator.Normalize(recoveryCode);
        return user.HasRecoveryCode && normalizedCode is not null
            ? VerifyPasswordAsync(normalizedCode, user.RecoveryCodeHash!, user.RecoveryCodeSalt!)
            : VerifyDummyRecoveryCodeAsync(recoveryCode);
    }

    private async Task<bool> VerifyDummyRecoveryCodeAsync(string recoveryCode)
    {
        var dummyHash = await _dummyRecoveryHash.Value;
        return await VerifyPasswordAsync(recoveryCode, dummyHash.Hash, dummyHash.Salt);
    }
}
