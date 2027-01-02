namespace StudentGradeManager.Services;

public static class PasswordValidator
{
    public static IReadOnlyList<string> Validate(string? password)
    {
        password ??= string.Empty;
        var errors = new List<string>();

        if (password.Length < 8)
        {
            errors.Add("Use at least 8 characters.");
        }

        if (!password.Any(char.IsUpper))
        {
            errors.Add("Include at least one uppercase letter.");
        }

        if (!password.Any(char.IsLower))
        {
            errors.Add("Include at least one lowercase letter.");
        }

        if (!password.Any(char.IsDigit))
        {
            errors.Add("Include at least one number.");
        }

        if (!password.Any(character => char.IsPunctuation(character) || char.IsSymbol(character)))
        {
            errors.Add("Include at least one special character.");
        }

        return errors;
    }
}
