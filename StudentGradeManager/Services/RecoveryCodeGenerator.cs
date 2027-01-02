using System.Security.Cryptography;

namespace StudentGradeManager.Services;

public interface IRecoveryCodeGenerator
{
    string Generate();
}

public sealed class RecoveryCodeGenerator : IRecoveryCodeGenerator
{
    private const int CodeByteLength = 24;
    private const int CodeCharacterLength = CodeByteLength * 2;

    public string Generate() => Convert.ToHexString(RandomNumberGenerator.GetBytes(CodeByteLength));

    public static string FormatForDisplay(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return string.Join("-", Enumerable.Range(0, code.Length / 4)
            .Select(index => code.Substring(index * 4, 4)));
    }

    public static string? Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var normalized = new string(code
            .Where(character => character != '-' && !char.IsWhiteSpace(character))
            .ToArray())
            .ToUpperInvariant();

        return normalized.Length == CodeCharacterLength && normalized.All(char.IsAsciiHexDigit)
            ? normalized
            : null;
    }
}
