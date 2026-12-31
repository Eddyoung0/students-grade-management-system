using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace StudentGradeManager.Data;

public interface IDatabaseInitializer
{
    Task InitializeAsync();
}

public sealed class AppDatabaseInitializer : IDatabaseInitializer
{
    private readonly Lazy<Task> _initialization;

    public AppDatabaseInitializer(
        IDbContextFactory<AppDbContext> contextFactory,
        ILogger<AppDatabaseInitializer> logger)
    {
        _initialization = new Lazy<Task>(
            async () =>
            {
                try
                {
                    await using var context = await contextFactory.CreateDbContextAsync();
                    await context.Database.EnsureCreatedAsync();
                }
                catch (DbException exception)
                {
                    logger.LogError(exception, "The local application database could not be initialized.");
                    throw;
                }
            },
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public Task InitializeAsync() => _initialization.Value;
}
