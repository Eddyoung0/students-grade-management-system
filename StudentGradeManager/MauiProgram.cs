using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using StudentGradeManager.Data;
using StudentGradeManager.Services;

namespace StudentGradeManager
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                });

            builder.Services.AddMauiBlazorWebView();
            builder.Services.AddDbContextFactory<AppDbContext>(options =>
                options.UseSqlite($"Data Source={Path.Combine(FileSystem.AppDataDirectory, "student-grade-manager.db3")}"));
            builder.Services.AddSingleton<IDatabaseInitializer, AppDatabaseInitializer>();
            builder.Services.AddSingleton<IPasswordHashingService, Pbkdf2PasswordHashingService>();
            builder.Services.AddSingleton<IRecoveryCodeGenerator, RecoveryCodeGenerator>();
            builder.Services.AddSingleton<IAuthenticationService, AuthenticationService>();
            builder.Services.AddSingleton<IAccountSetupService, AccountSetupService>();
            builder.Services.AddSingleton<IPasswordManagementService, PasswordManagementService>();
            builder.Services.AddSingleton<IUserSession, UserSession>();
            builder.Services.AddSingleton<ILogoutService, LogoutService>();
            builder.Services.AddSingleton<IPinPepperStore, SecureStoragePinPepperStore>();
            builder.Services.AddSingleton<IPinService, PinService>();
            builder.Services.AddSingleton<IApplicationUnlockService, ApplicationUnlockService>();
            builder.Services.AddSingleton<IThemePreferenceStore, MauiThemePreferenceStore>();
            builder.Services.AddSingleton<IThemeService, ThemeService>();

#if DEBUG
    		builder.Services.AddBlazorWebViewDeveloperTools();
    		builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
