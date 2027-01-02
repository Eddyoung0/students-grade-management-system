using System.Security.Cryptography;

namespace StudentGradeManager.Services;

public sealed record PasswordHashResult(byte[] Hash, byte[] Salt);

public interface IPasswordHashingService
{
    PasswordHashResult HashPassword(string password);
    bool VerifyPassword(string password, byte[] hash, byte[] salt);
}

public sealed class Pbkdf2PasswordHashingService : IPasswordHashingService
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int IterationCount = 600_000;

    public PasswordHashResult HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            IterationCount,
            HashAlgorithmName.SHA256,
            HashSize);

        return new PasswordHashResult(hash, salt);
    }

    public bool VerifyPassword(string password, byte[] hash, byte[] salt)
    {
        if (string.IsNullOrEmpty(password) || hash.Length != HashSize || salt.Length != SaltSize)
        {
            return false;
        }

        var derivedHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            IterationCount,
            HashAlgorithmName.SHA256,
            HashSize);

        return CryptographicOperations.FixedTimeEquals(derivedHash, hash);
    }
}
