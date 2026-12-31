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
                    await EnsureUserSecurityColumnsAsync(context);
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

    private static async Task EnsureUserSecurityColumnsAsync(AppDbContext context)
    {
        await context.Database.OpenConnectionAsync();
        try
        {
            var connection = context.Database.GetDbConnection();
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "PRAGMA table_info('Users');";
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    columns.Add(reader.GetString(1));
                }
            }

            var additions = new (string Name, string Definition)[]
            {
                ("RecoveryCodeHash", "BLOB NULL"),
                ("RecoveryCodeSalt", "BLOB NULL"),
                ("RecoveryFailedAttempts", "INTEGER NOT NULL DEFAULT 0"),
                ("RecoveryLockedUntilUtc", "TEXT NULL"),
                ("PinHash", "BLOB NULL"),
                ("PinSalt", "BLOB NULL"),
                ("PinFailedAttempts", "INTEGER NOT NULL DEFAULT 0"),
                ("PinLockedUntilUtc", "TEXT NULL")
            };

            foreach (var (name, definition) in additions)
            {
                if (columns.Contains(name))
                {
                    continue;
                }

                await using var command = connection.CreateCommand();
                command.CommandText = $"ALTER TABLE \"Users\" ADD COLUMN \"{name}\" {definition};";
                await command.ExecuteNonQueryAsync();
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
