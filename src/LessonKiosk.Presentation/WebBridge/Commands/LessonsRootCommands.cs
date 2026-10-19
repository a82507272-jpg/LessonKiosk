using System.IO;
using System.Text.Json;
using System.Windows;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Presentation.WebBridge.Commands;

/// <summary>
/// פקודת מנהל להגדרת נתיב ספריית השיעורים הראשית במערכת.
/// </summary>
public class SetLessonsRootCommand : IWebCommand
{
    private readonly ILessonsPathProvider _pathProvider;

    public string Action => "setLessonsRoot";
    public bool RequiresAdmin => true;

    public SetLessonsRootCommand(ILessonsPathProvider pathProvider)
    {
        _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string newPath = payload.TryGetProperty("newPath", out var p) ? p.GetString() ?? string.Empty : string.Empty;

        var result = await _pathProvider.UpdateLessonsRootAsync(newPath, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.ErrorMessage ?? "נכשל עדכון ספריית השיעורים.");
        }

        return new
        {
            success = true,
            previousRoot = result.PreviousRoot,
            newRoot = result.NewRoot,
            passwordsPreserved = result.PasswordsPreserved,
            passwordsRemapped = result.PasswordsRemapped,
            passwordsRemoved = result.PasswordsRemoved
        };
    }
}

/// <summary>
/// פקודת מנהל לפתיחת חלון עיון ובחירת תיקייה מקומית במחשב (OpenFolderDialog).
/// </summary>
public class PickFolderCommand : IWebCommand
{
    private readonly ILessonsPathProvider _pathProvider;

    public string Action => "pickFolder";
    public bool RequiresAdmin => true;

    public PickFolderCommand(ILessonsPathProvider pathProvider)
    {
        _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));
    }

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string? initialPath = payload.TryGetProperty("initialPath", out var p) ? p.GetString() : null;
        if (string.IsNullOrWhiteSpace(initialPath))
        {
            initialPath = _pathProvider.CurrentLessonsRoot;
        }

        string? selectedPath = null;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.HasShutdownStarted)
        {
            dispatcher.Invoke(() =>
            {
                var dialog = new Microsoft.Win32.OpenFolderDialog
                {
                    Title = "בחר ספריית שיעורים ראשית",
                    InitialDirectory = Directory.Exists(initialPath) ? initialPath : Environment.GetFolderPath(Environment.SpecialFolder.MyComputer)
                };

                var mainWindow = Application.Current?.MainWindow;
                if (dialog.ShowDialog(mainWindow) == true)
                {
                    selectedPath = dialog.FolderName;
                }
            });
        }

        return Task.FromResult<object?>(new
        {
            selectedPath
        });
    }
}
