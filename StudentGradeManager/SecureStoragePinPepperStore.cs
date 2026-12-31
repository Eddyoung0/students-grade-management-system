using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using StudentGradeManager.Services;

namespace StudentGradeManager;

public sealed class SecureStoragePinPepperStore(ILogger<SecureStoragePinPepperStore> logger)
    : IPinPepperStore
{
    private const int PepperLength = 32;
    private static readonly SemaphoreSlim StorageGate = new(1, 1);
    private const string KeyPrefix = "student-grade-manager.pin-pepper.";

    public async Task<byte[]?> GetExistingPepperAsync(int userId)
    {
        try
        {
            return await ReadPepperAsync(userId);
        }
        catch (Exception exception) when (IsSecureStorageException(exception))
        {
            logger.LogError(exception, "Secure storage could not read the PIN key.");
            throw new PinPepperUnavailableException(exception);
        }
    }

    public async Task<byte[]> GetOrCreatePepperAsync(int userId)
    {
        await StorageGate.WaitAsync();
        try
        {
            byte[]? existingPepper;
            try
            {
                existingPepper = await ReadPepperAsync(userId);
            }
            catch (FormatException)
            {
                SecureStorage.Default.Remove(GetKey(userId));
                existingPepper = null;
            }

            if (existingPepper is not null)
            {
                return existingPepper;
            }

            var pepper = RandomNumberGenerator.GetBytes(PepperLength);
            await SecureStorage.Default.SetAsync(GetKey(userId), Convert.ToBase64String(pepper));
            return pepper;
        }
        catch (Exception exception) when (IsSecureStorageException(exception))
        {
            logger.LogError(exception, "Secure storage could not save the PIN key.");
            throw new PinPepperUnavailableException(exception);
        }
        finally
        {
            StorageGate.Release();
        }
    }

    private static async Task<byte[]?> ReadPepperAsync(int userId)
    {
        var value = await SecureStorage.Default.GetAsync(GetKey(userId));
        if (value is null)
        {
            return null;
        }

        var pepper = Convert.FromBase64String(value);
        if (pepper.Length != PepperLength)
        {
            throw new FormatException("The stored PIN key has an invalid length.");
        }

        return pepper;
    }

    private static string GetKey(int userId) => $"{KeyPrefix}{userId}";

    private static bool IsSecureStorageException(Exception exception) =>
        exception is CryptographicException
            or FormatException
            or InvalidOperationException
            or NotSupportedException
            or ArgumentException;
}
