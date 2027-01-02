namespace StudentGradeManager.Services;

public static class PinValidator
{
    public static IReadOnlyList<string> Validate(string? pin)
    {
        if (string.IsNullOrEmpty(pin))
        {
            return new[] { "Enter a PIN." };
        }

        var errors = new List<string>();
        if (pin.Length is < 4 or > 6)
        {
            errors.Add("PIN must be 4 to 6 digits.");
        }

        if (!pin.All(char.IsAsciiDigit))
        {
            errors.Add("PIN must contain digits only.");
        }

        return errors;
    }
}
