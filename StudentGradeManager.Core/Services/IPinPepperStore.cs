namespace StudentGradeManager.Services;

public interface IPinPepperStore
{
    Task<byte[]?> GetExistingPepperAsync(int userId);
    Task<byte[]> GetOrCreatePepperAsync(int userId);
}

public sealed class PinPepperUnavailableException : Exception
{
    public PinPepperUnavailableException(Exception innerException)
        : base("The secure PIN key is unavailable.", innerException)
    {
    }
}
