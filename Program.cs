using HMS.Data;
using HMS.Forms;
using HMS.Forms.Dialogs;
using HMS.Services;

namespace HMS;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportFatalError("UI Thread", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ReportFatalError("AppDomain", e.ExceptionObject as Exception ?? new Exception(Convert.ToString(e.ExceptionObject)));
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLogger.Error("TaskScheduler", "Unobserved task exception", e.Exception);
            e.SetObserved();
        };

        try
        {
            AppLogger.Info("Startup", $"Initializing HMS using database at '{Database.DatabasePath}'.");

            Database.Initialize();
            DatabaseMigrations.Apply();

            if (!Database.HasAnyAdministrator())
            {
                using InitialAdminSetupDialog setupDialog = new();
                if (setupDialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
            }

            while (true)
            {
                AppSession.End();

                using LoginForm loginForm = new();

                DialogResult loginResult = loginForm.ShowDialog();

                if (loginResult != DialogResult.OK || loginForm.AuthenticatedUser is null)
                    break;

                using MainForm mainForm = new(loginForm.AuthenticatedUser);
                DialogResult mainResult = mainForm.ShowDialog();

                if (mainResult != DialogResult.Retry)
                    break;
            }
        }
        catch (Exception ex)
        {
            ReportFatalError("Startup", ex);
        }
    }

    private static void ReportFatalError(string source, Exception ex)
    {
        AppLogger.Fatal("Crash", $"Unhandled exception in {source}.", ex);

        MessageBox.Show(
            $"An unexpected error occurred ({source}):\n\n{ex.Message}\n\n" +
            $"Details have been written to:\n{AppLogger.CurrentLogFile}",
            "HMS Error",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error
        );
    }
}
