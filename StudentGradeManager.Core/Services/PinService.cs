using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StudentGradeManager.Data;

namespace StudentGradeManager.Services;

public enum PinStatus
{
    Success,
    InvalidInput,
    InvalidPin,
    PinMismatch,
    IncorrectPin,
    TemporarilyLocked,
    PinNotConfigured,
    SessionUnavailable,
    SecureStorageUnavailable,
    DatabaseUnavailable
}

public sealed record PinResult(
    PinStatus Status,
    int? AttemptsRemaining = null,
    DateTime? LockedUntilUtc = null);

public interface IPinService
{
    Task<PinResult> ConfigurePinAsync(int userId, string pin, string confirmPin);
    Task<PinResult> VerifyAndUnlockAsync(string pin);
}

public sealed class PinService(
    IDbContextFactory<AppDbContext> contextFactory,
    IPasswordHashingService passwordHashingService,
    IPinPepperStore pepperStore,
    IUserSession userSession,
    ILogger<PinService> logger) : IPinService
{
    private const int MaximumFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private readonly SemaphoreSlim _unlockGate = new(1, 1);

    public async Task<PinResult> ConfigurePinAsync(int userId, string pin, string confirmPin)
    {
        if (userId <= 0 || !userSession.IsAuthenticated || userSession.IsLocked
            || userSession.UserId != userId)
        {
            return new PinResult(PinStatus.SessionUnavailable);
        }

        if (PinValidator.Validate(pin).Count > 0 || PinValidator.Validate(confirmPin).Count > 0)
        {
            return new PinResult(PinStatus.InvalidPin);
        }

        if (!string.Equals(pin, confirmPin, StringComparison.Ordinal))
        {
            return new PinResult(PinStatus.PinMismatch);
        }

        try
        {
            await using var context = await contextFactory.CreateDbContextAsync();
            var user = await context.Users.SingleOrDefaultAsync(candidate => candidate.Id == userId);
            if (user is null || !user.IsActive)
            {
                return new PinResult(PinStatus.SessionUnavailable);
            }

            var pepper = await pepperStore.GetOrCreatePepperAsync(userId);
            PasswordHashResult pinHash;
            try
            {
                pinHash = await HashPinAsync(pin, pepper);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pepper);
            }

            await using var transaction =
                await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            user.PinHash = pinHash.Hash;
            user.PinSalt = pinHash.Salt;
            user.PinFailedAttempts = 0;
            user.PinLockedUntilUtc = null;
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            userSession.MarkPinConfigured();
            return new PinResult(PinStatus.Success);
        }
        catch (PinPepperUnavailableException exception)
        {
            logger.LogError(exception, "The secure storage key for a PIN is unavailable.");
            return new PinResult(PinStatus.SecureStorageUnavailable);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "A database error occurred while configuring a PIN.");
            return new PinResult(PinStatus.DatabaseUnavailable);
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "A database error occurred while configuring a PIN.");
            return new PinResult(PinStatus.DatabaseUnavailable);
        }
    }

    public async Task<PinResult> VerifyAndUnlockAsync(string pin)
    {
        if (string.IsNullOrEmpty(pin))
        {
            return new PinResult(PinStatus.InvalidInput);
        }

        if (PinValidator.Validate(pin).Count > 0)
        {
            return new PinResult(PinStatus.InvalidPin);
        }

        if (!userSession.IsAuthenticated || !userSession.IsLocked
            || userSession.UserId is not int userId)
        {
            return new PinResult(PinStatus.SessionUnavailable);
        }

        await _unlockGate.WaitAsync();
        try
        {
            return await VerifyAndUnlockCoreAsync(userId, pin);
        }
        finally
        {
            _unlockGate.Release();
        }
    }

    private async Task<PinResult> VerifyAndUnlockCoreAsync(int userId, string pin)
    {
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync();
            var user = await context.Users.SingleOrDefaultAsync(candidate => candidate.Id == userId);
            if (user is null || !user.IsActive)
            {
                return new PinResult(PinStatus.SessionUnavailable);
            }

            if (!user.IsPinConfigured)
            {
                return new PinResult(PinStatus.PinNotConfigured);
            }

            var now = DateTime.UtcNow;
            if (user.PinLockedUntilUtc > now)
            {
                return new PinResult(
                    PinStatus.TemporarilyLocked,
                    LockedUntilUtc: user.PinLockedUntilUtc);
            }

            if (user.PinLockedUntilUtc.HasValue)
            {
                user.PinFailedAttempts = 0;
                user.PinLockedUntilUtc = null;
            }

            var pepper = await pepperStore.GetExistingPepperAsync(userId);
            if (pepper is null)
            {
                return new PinResult(PinStatus.SecureStorageUnavailable);
            }

            bool matches;
            try
            {
                var pinMaterial = DerivePinMaterial(pin, pepper);
                matches = await Task.Run(
                    () => passwordHashingService.VerifyPassword(pinMaterial, user.PinHash!, user.PinSalt!));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pepper);
            }

            await using var transaction =
                await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (!matches)
            {
                user.PinFailedAttempts =
                    Math.Clamp(user.PinFailedAttempts, 0, MaximumFailedAttempts - 1) + 1;

                if (user.PinFailedAttempts >= MaximumFailedAttempts)
                {
                    user.PinLockedUntilUtc = now.Add(LockoutDuration);
                }

                await context.SaveChangesAsync();
                await transaction.CommitAsync();

                return user.PinLockedUntilUtc > now
                    ? new PinResult(PinStatus.TemporarilyLocked, LockedUntilUtc: user.PinLockedUntilUtc)
                    : new PinResult(
                        PinStatus.IncorrectPin,
                        AttemptsRemaining: MaximumFailedAttempts - user.PinFailedAttempts);
            }

            user.PinFailedAttempts = 0;
            user.PinLockedUntilUtc = null;
            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return userSession.Unlock(userId)
                ? new PinResult(PinStatus.Success)
                : new PinResult(PinStatus.SessionUnavailable);
        }
        catch (PinPepperUnavailableException exception)
        {
            logger.LogError(exception, "The secure storage key for a PIN is unavailable.");
            return new PinResult(PinStatus.SecureStorageUnavailable);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "A database error occurred while verifying a PIN.");
            return new PinResult(PinStatus.DatabaseUnavailable);
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "A database error occurred while verifying a PIN.");
            return new PinResult(PinStatus.DatabaseUnavailable);
        }
    }

    private Task<PasswordHashResult> HashPinAsync(string pin, byte[] pepper)
    {
        var pinMaterial = DerivePinMaterial(pin, pepper);
        return Task.Run(() => passwordHashingService.HashPassword(pinMaterial));
    }

    private static string DerivePinMaterial(string pin, byte[] pepper)
    {
        var pinBytes = Encoding.UTF8.GetBytes(pin);
        byte[]? protectedPin = null;
        try
        {
            protectedPin = HMACSHA256.HashData(pepper, pinBytes);
            return Convert.ToBase64String(protectedPin);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pinBytes);
            if (protectedPin is not null)
            {
                CryptographicOperations.ZeroMemory(protectedPin);
            }
        }
    }
}
