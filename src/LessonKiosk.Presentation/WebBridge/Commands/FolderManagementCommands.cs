using System.IO;
using System.Text.Json;
using LessonKiosk.Core.Services;
using LessonKiosk.Core.Utilities;
using LessonKiosk.Enforcement;

namespace LessonKiosk.Presentation.WebBridge.Commands;

/// <summary>
/// פקודת עיון ודפדוף מאוחדת (סעיף 3 בעדכון ארכיטקטורה).
/// תומכת בסריקת ספריית השיעורים (עם אכיפת סיסמאות Backend Invariant) וסריקת תיקיית ה-USB.
/// </summary>
public class BrowseFolderCommand : IWebCommand
{
    private readonly IFolderTreeService _treeService;
    private readonly IFolderPasswordService _passwordService;
    private readonly AdminExitGate? _adminExitGate;

    public string Action => "browseFolder";
    public bool RequiresAdmin => false;

    public BrowseFolderCommand(
        IFolderTreeService treeService,
        IFolderPasswordService passwordService,
        AdminExitGate? adminExitGate = null)
    {
        _treeService = treeService ?? throw new ArgumentNullException(nameof(treeService));
        _passwordService = passwordService ?? throw new ArgumentNullException(nameof(passwordService));
        _adminExitGate = adminExitGate;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string path = payload.TryGetProperty("path", out var p) ? p.GetString() ?? string.Empty : string.Empty;
        string? password = payload.TryGetProperty("password", out var pwd) ? pwd.GetString() : null;
        string mode = payload.TryGetProperty("mode", out var m) ? m.GetString() ?? "both" : "both"; // "file" | "folder" | "both"
        string? allowedUsbRoot = payload.TryGetProperty("allowedUsbRoot", out var aur) ? aur.GetString() : null;

        List<string>? allowedExts = null;
        if (payload.TryGetProperty("allowedExtensions", out var extsProp) && extsProp.ValueKind == JsonValueKind.Array)
        {
            allowedExts = new List<string>();
            foreach (var ext in extsProp.EnumerateArray())
            {
                var s = ext.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                {
                    allowedExts.Add(s.Trim().ToLowerInvariant());
                }
            }
        }

        // תמיכה בסריקת כונן USB חיצוני (נתיב מוחלט)
        if (Path.IsPathRooted(path))
        {
            bool isAdmin = _adminExitGate?.IsInAdminMode == true;
            if (!isAdmin)
            {
                if (string.IsNullOrWhiteSpace(allowedUsbRoot))
                {
                    throw new UnauthorizedAccessException("חריגת הרשאה: סריקת נתיבים מוחלטים מותרת אך ורק בתוך תיקיית ה-USB המורשית.");
                }

                string normTarget = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string normUsbRoot = Path.GetFullPath(allowedUsbRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!normTarget.StartsWith(normUsbRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    !normTarget.Equals(normUsbRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException("חריגת הרשאה: ניסיון סריקה מחוץ לתיקיית ה-USB המורשית.");
                }
            }

            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }

            var dirInfo = new DirectoryInfo(path);
            var subDirs = new List<object>();

            var dirEnumOptions = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = false,
                ReturnSpecialDirectories = false,
                AttributesToSkip = FileAttributes.System | FileAttributes.Hidden
            };

            try
            {
                foreach (var d in dirInfo.EnumerateDirectories("*", dirEnumOptions))
                {
                    try
                    {
                        if (d.Name.StartsWith('.')) continue;

                        int subFolderCount = 0;
                        try
                        {
                            subFolderCount = d.EnumerateDirectories("*", dirEnumOptions).Count();
                        }
                        catch
                        {
                            subFolderCount = 0;
                        }

                        subDirs.Add(new
                        {
                            name = d.Name,
                            path = d.FullName,
                            isProtected = false,
                            subFolderCount
                        });
                    }
                    catch
                    {
                        // לדלג על תיקייה שלא ניתן לגשת אליה
                    }
                }
            }
            catch
            {
                // אם תיקיית האב חסומה
            }

            subDirs = subDirs.OrderBy(d => ((dynamic)d).name).ToList();

            var filesList = new List<object>();
            if (!mode.Equals("folder", StringComparison.OrdinalIgnoreCase))
            {
                var fileEnumOptions = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = false,
                    ReturnSpecialDirectories = false,
                    AttributesToSkip = FileAttributes.System | FileAttributes.Hidden
                };

                try
                {
                    foreach (var f in dirInfo.EnumerateFiles("*", fileEnumOptions))
                    {
                        try
                        {
                            if (f.Name.StartsWith('.')) continue;
                            if (allowedExts != null && allowedExts.Count > 0 && !allowedExts.Contains(f.Extension.ToLowerInvariant()))
                                continue;

                            var duration = AudioDurationHelper.GetDuration(f.FullName);
                            string durationStr = duration.HasValue ? AudioDurationHelper.FormatDuration(duration.Value) : "--";

                            filesList.Add(new
                            {
                                fileName = f.Name,
                                relativePath = f.FullName,
                                fullPath = f.FullName,
                                sizeBytes = f.Length,
                                fileExtension = f.Extension,
                                lastModified = f.LastWriteTimeUtc,
                                duration = durationStr
                            });
                        }
                        catch
                        {
                            // לדלג על קובץ שלא ניתן לגשת אליו
                        }
                    }
                }
                catch
                {
                    // אם חסומה גישה לקבצים
                }
            }

            return new
            {
                currentPath = path,
                isProtected = false,
                folders = subDirs,
                files = filesList
            };
        }

        // סריקת ספריית השיעורים - אכיפת סיסמה ב-Core (למנהל מלא מותרת כניסה ללא סיסמה)
        bool isFullAdmin = _adminExitGate?.IsInAdminMode == true;
        var folderNode = await _treeService.GetFolderAsync(path, password, bypassPassword: isFullAdmin, cancellationToken);
        var folders = folderNode.SubFolders.Select(sf => new
        {
            name = sf.Name,
            path = sf.RelativePath,
            isProtected = sf.IsPasswordProtected,
            subFolderCount = sf.SubFolders.Count,
            totalSizeBytes = sf.IsPasswordProtected ? null : sf.IndexedSizeBytes,
            totalFileCount = sf.IsPasswordProtected ? null : sf.IndexedFileCount
        }).ToList();

        var files = new List<object>();
        if (!mode.Equals("folder", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var f in folderNode.Files)
            {
                if (allowedExts != null && allowedExts.Count > 0 && !allowedExts.Contains(f.FileExtension.ToLowerInvariant()))
                    continue;

                files.Add(new
                {
                    fileName = f.FileName,
                    relativePath = f.RelativePath,
                    fullPath = f.FullPath,
                    sizeBytes = f.SizeBytes,
                    fileExtension = f.FileExtension,
                    lastModified = f.LastModified,
                    duration = f.FormattedDuration
                });
            }
        }

        return new
        {
            currentPath = folderNode.RelativePath,
            isProtected = folderNode.IsPasswordProtected,
            folders,
            files
        };
    }
}

/// <summary>
/// פקודת יצירת תיקייה עם אכיפת גבולות הרשאה (סעיף 6.2 בעדכון ארכיטקטורה).
/// </summary>
public class CreateFolderCommand : IWebCommand
{
    private readonly IFolderTreeService _treeService;
    private readonly AdminExitGate _adminExitGate;

    public string Action => "createFolder";
    public bool RequiresAdmin => false;

    public CreateFolderCommand(IFolderTreeService treeService, AdminExitGate adminExitGate)
    {
        _treeService = treeService;
        _adminExitGate = adminExitGate;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string parentPath = payload.GetProperty("parentPath").GetString()!;
        string folderName = payload.GetProperty("folderName").GetString()!;
        string? allowedUsbRoot = payload.TryGetProperty("allowedUsbRoot", out var root) ? root.GetString() : null;

        await _treeService.CreateFolderAsync(parentPath, folderName, _adminExitGate.IsInAdminMode, allowedUsbRoot, cancellationToken);
        return new { success = true };
    }
}

/// <summary>
/// פקודת שינוי שם פריט (קובץ או תיקייה) עם אכיפת גבולות.
/// </summary>
public class RenameEntryCommand : IWebCommand
{
    private readonly IFolderTreeService _treeService;
    private readonly AdminExitGate _adminExitGate;

    public string Action => "renameEntry";
    public bool RequiresAdmin => false;

    public RenameEntryCommand(IFolderTreeService treeService, AdminExitGate adminExitGate)
    {
        _treeService = treeService;
        _adminExitGate = adminExitGate;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string targetPath = payload.GetProperty("targetPath").GetString()!;
        string newName = payload.GetProperty("newName").GetString()!;
        string? allowedUsbRoot = payload.TryGetProperty("allowedUsbRoot", out var root) ? root.GetString() : null;

        await _treeService.RenameEntryAsync(targetPath, newName, _adminExitGate.IsInAdminMode, allowedUsbRoot, cancellationToken);
        return new { success = true };
    }
}

/// <summary>
/// פקודת מחיקת פריט עם אכיפת גבולות.
/// </summary>
public class DeleteEntryCommand : IWebCommand
{
    private readonly IFolderTreeService _treeService;
    private readonly AdminExitGate _adminExitGate;

    public string Action => "deleteEntry";
    public bool RequiresAdmin => false;

    public DeleteEntryCommand(IFolderTreeService treeService, AdminExitGate adminExitGate)
    {
        _treeService = treeService;
        _adminExitGate = adminExitGate;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string targetPath = payload.GetProperty("targetPath").GetString()!;
        string? allowedUsbRoot = payload.TryGetProperty("allowedUsbRoot", out var root) ? root.GetString() : null;

        await _treeService.DeleteEntryAsync(targetPath, _adminExitGate.IsInAdminMode, allowedUsbRoot, cancellationToken);
        return new { success = true };
    }
}

/// <summary>
/// פקודת חיפוש קבצים ותיקיות (סעיף 6.1 בעדכון ארכיטקטורה).
/// </summary>
public class SearchFolderTreeCommand : IWebCommand
{
    private readonly IFolderTreeService _treeService;

    public string Action => "searchFolderTree";
    public bool RequiresAdmin => false;

    public SearchFolderTreeCommand(IFolderTreeService treeService)
    {
        _treeService = treeService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string query = payload.TryGetProperty("query", out var q) ? q.GetString() ?? string.Empty : string.Empty;
        var results = await _treeService.SearchAllAsync(query, cancellationToken);
        return results;
    }
}

/// <summary>
/// פקודה לקבלת ויצירת נתיב תיקיית היעד המוגדרת בכונן USB (סעיף 7 בעדכון ארכיטקטורה).
/// </summary>
public class ResolveUsbDestinationCommand : IWebCommand
{
    private readonly IFileCopyService _copyService;
    private readonly IConfigService? _configService;

    public string Action => "resolveUsbDestination";
    public bool RequiresAdmin => false;

    public ResolveUsbDestinationCommand(IFileCopyService copyService, IConfigService? configService = null)
    {
        _copyService = copyService;
        _configService = configService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string driveLetter = payload.GetProperty("driveLetter").GetString()!;
        string? scope = payload.TryGetProperty("scope", out var s) && s.ValueKind == JsonValueKind.String
            ? s.GetString()
            : null;

        string? overrideFolderName = null;
        if (string.Equals(scope, "priEtzChaim", StringComparison.OrdinalIgnoreCase))
        {
            var cfg = _configService != null ? await _configService.GetConfigAsync(cancellationToken) : null;
            overrideFolderName = !string.IsNullOrWhiteSpace(cfg?.PriEtzChaimDestinationFolderName)
                ? cfg.PriEtzChaimDestinationFolderName
                : "פרי עץ חיים";
        }

        string fullPath = await _copyService.ResolveDestinationFolderAsync(driveLetter, overrideFolderName, cancellationToken);
        return new { destinationPath = fullPath };
    }
}

/// <summary>
/// פקודה אסינכרונית לשליפת משך שמע של רשימת קבצים בעמוד הפתוח, עם מטמון בזיכרון כדי שפתיחת תיקייה לא תיחסם.
/// </summary>
public class GetAudioDurationsCommand : IWebCommand
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (DateTime LastWriteUtc, string Duration)> Cache = new(StringComparer.OrdinalIgnoreCase);

    private readonly ILessonsPathProvider _pathProvider;
    private readonly IFolderPasswordService _passwordService;
    private readonly AdminExitGate? _adminExitGate;

    public string Action => "getAudioDurations";
    public bool RequiresAdmin => false;

    public GetAudioDurationsCommand(
        ILessonsPathProvider pathProvider,
        IFolderPasswordService passwordService,
        AdminExitGate? adminExitGate = null)
    {
        _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));
        _passwordService = passwordService ?? throw new ArgumentNullException(nameof(passwordService));
        _adminExitGate = adminExitGate;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        var durations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (payload.ValueKind != JsonValueKind.Object ||
            !payload.TryGetProperty("paths", out var pathsProp) ||
            pathsProp.ValueKind != JsonValueKind.Array)
        {
            return new { durations };
        }

        string rootFull = Path.GetFullPath(_pathProvider.CurrentLessonsRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        bool isFullAdmin = _adminExitGate?.IsInAdminMode == true;

        var requested = new List<string>();
        foreach (var el in pathsProp.EnumerateArray())
        {
            var s = el.GetString();
            if (!string.IsNullOrWhiteSpace(s))
                requested.Add(s);
        }

        await Task.Run(async () =>
        {
            foreach (var rawPath in requested)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    string rel = rawPath.Replace('\\', '/').Trim('/');
                    string full = Path.IsPathRooted(rawPath)
                        ? Path.GetFullPath(rawPath)
                        : Path.GetFullPath(Path.Combine(rootFull, rawPath.Replace('/', Path.DirectorySeparatorChar)));

                    if (!full.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (Path.IsPathRooted(rawPath))
                        rel = full[(rootFull.Length + 1)..].Replace('\\', '/').Trim('/');

                    if (!isFullAdmin)
                    {
                        int lastSlash = rel.LastIndexOf('/');
                        string folderRel = lastSlash >= 0 ? rel[..lastSlash] : string.Empty;
                        if (await _passwordService.IsFolderProtectedAsync(folderRel, cancellationToken))
                            continue;
                    }

                    if (!File.Exists(full))
                        continue;

                    DateTime lastWrite = File.GetLastWriteTimeUtc(full);
                    if (Cache.TryGetValue(full, out var cached) && cached.LastWriteUtc == lastWrite)
                    {
                        durations[rawPath] = cached.Duration;
                        continue;
                    }

                    var ts = AudioDurationHelper.GetDuration(full);
                    string formatted = ts.HasValue ? AudioDurationHelper.FormatDuration(ts.Value) : "--";
                    Cache[full] = (lastWrite, formatted);
                    durations[rawPath] = formatted;
                }
                catch
                {
                    // דילוג על קובץ לא נגיש/לא תקין
                }
            }
        }, cancellationToken);

        return new { durations };
    }
}
