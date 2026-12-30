using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LessonKiosk.Core.Exceptions;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות ניהול סיסמאות לתיקיות עם גיבוב מאובטח PBKDF2-SHA256.
/// שומר את נתוני הגיבוב בקובץ JSON מקומי באופן מוצפן/מגובב וללא טקסט גלוי.
/// </summary>
public class FolderPasswordService : IFolderPasswordService
{
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 32;
    private const int Iterations = 100_000;
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    /// <summary>
    /// מפתח שמירת הגיבוב של סיסמת/קוד התוכן והבקשות המאוחד.
    /// </summary>
    public const string UnifiedPasswordKey = "__unified_content_pin__";

    /// <summary>
    /// קוד ברירת המחדל הראשוני לתוכן ולבקשות שיעורים.
    /// </summary>
    public const string DefaultInitialContentPassword = "1234";

    private readonly string _storageFilePath;
    private string _lessonsRootPath;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Dictionary<string, string> _passwordHashes = new(StringComparer.OrdinalIgnoreCase);
    private bool _isLoaded;

    /// <inheritdoc />
    public event Action? PasswordSettingsChanged;

    /// <summary>
    /// בנאי ראשי.
    /// </summary>
    /// <param name="storageFilePath">נתיב לקובץ JSON לשמירת הסיסמאות המגובבות (ברירת מחדל: data/config/folder_passwords.json)</param>
    /// <param name="lessonsRootPath">נתיב שורש של תיקיית השיעורים לנרמול נתיבים יחסיים</param>
    public FolderPasswordService(string? storageFilePath = null, string? lessonsRootPath = null)
    {
        _storageFilePath = storageFilePath ?? AppDataPaths.GetDefaultConfigPath("folder_passwords.json");
        _lessonsRootPath = lessonsRootPath ?? AppDataPaths.GetDefaultLessonsDirectory();
    }

    /// <summary>
    /// בנאי התומך בספק נתיב שורש דינמי.
    /// </summary>
    public FolderPasswordService(string? storageFilePath, ILessonsPathProvider pathProvider)
    {
        _storageFilePath = storageFilePath ?? AppDataPaths.GetDefaultConfigPath("folder_passwords.json");
        _lessonsRootPath = pathProvider?.CurrentLessonsRoot ?? AppDataPaths.GetDefaultLessonsDirectory();
        if (pathProvider != null)
        {
            AttachPathProvider(pathProvider);
        }
    }

    /// <summary>
    /// מצמיד ספק נתיב דינמי ומאזין לשינויים בנתיב השורש.
    /// </summary>
    public void AttachPathProvider(ILessonsPathProvider pathProvider)
    {
        ArgumentNullException.ThrowIfNull(pathProvider);
        _lock.Wait();
        try
        {
            _lessonsRootPath = pathProvider.CurrentLessonsRoot;
        }
        finally
        {
            _lock.Release();
        }

        pathProvider.LessonsRootChanged += (newPath) =>
        {
            _lock.Wait();
            try
            {
                _lessonsRootPath = newPath;
            }
            finally
            {
                _lock.Release();
            }
            PasswordSettingsChanged?.Invoke();
        };
    }

    /// <inheritdoc />
    public async Task EnsureAuthorizedAsync(string folderPath, string? providedPassword, CancellationToken cancellationToken = default)
    {
        bool isAuthorized = await VerifyPasswordAsync(folderPath, providedPassword, cancellationToken);
        if (!isAuthorized)
        {
            throw new UnauthorizedFolderAccessException(folderPath);
        }
    }

    /// <inheritdoc />
    public async Task<bool> IsFolderProtectedAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);

        string normalized = NormalizePath(folderPath);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            return FindProtectionEntry(normalized) != null;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> VerifyPasswordAsync(string folderPath, string? password, CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);

        string normalized = NormalizePath(folderPath);
        string? folderHash = null;
        string? unifiedHash = null;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var entry = FindProtectionEntry(normalized);
            if (entry == null)
            {
                return true;
            }

            folderHash = entry.Value.Value;
            _passwordHashes.TryGetValue(UnifiedPasswordKey, out unifiedHash);
        }
        finally
        {
            _lock.Release();
        }

        // אם התיקייה מוגנת אך לא סופקה סיסמה
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        // 1. בדיקה מול הסיסמה הספציפית שנשמרה לתיקייה
        if (folderHash != null && VerifyPasswordHash(password, folderHash))
        {
            return true;
        }

        // 2. בדיקה מול הסיסמה המאוחדת אם הוגדרה
        if (!string.IsNullOrEmpty(unifiedHash) && VerifyPasswordHash(password, unifiedHash))
        {
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async Task SetFolderPasswordAsync(string folderPath, string password, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        await EnsureLoadedAsync(cancellationToken);

        string normalized = NormalizePath(folderPath);
        string hash = HashPassword(password);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            // תמיד מסנכרן את קוד האחראי המשותף עבור כלל התיקיות
            _passwordHashes[UnifiedPasswordKey] = hash;
            _passwordHashes[normalized] = hash;
            await SaveToFileAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }

        PasswordSettingsChanged?.Invoke();
    }

    /// <inheritdoc />
    public async Task RemoveFolderPasswordAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderPath);

        await EnsureLoadedAsync(cancellationToken);

        string normalized = NormalizePath(folderPath);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_passwordHashes.Remove(normalized))
            {
                await SaveToFileAsync(cancellationToken);
            }
        }
        finally
        {
            _lock.Release();
        }

        PasswordSettingsChanged?.Invoke();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetProtectedFolderPathsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            return _passwordHashes.Keys
                .Where(k => !k.Equals(UnifiedPasswordKey, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task SetUnifiedContentPasswordAsync(string newPassword, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPassword);

        await EnsureLoadedAsync(cancellationToken);

        string hash = HashPassword(newPassword);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            _passwordHashes[UnifiedPasswordKey] = hash;

            // עדכון כל התיקיות המוגנות לעשות שימוש בסיסמה המאוחדת החדשה
            var folderKeys = _passwordHashes.Keys
                .Where(k => !k.Equals(UnifiedPasswordKey, StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var key in folderKeys)
            {
                _passwordHashes[key] = hash;
            }

            await SaveToFileAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }

        PasswordSettingsChanged?.Invoke();
    }

    /// <inheritdoc />
    public async Task<bool> VerifyContentPasswordAsync(string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(password))
            return false;

        await EnsureLoadedAsync(cancellationToken);

        string unifiedHash;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (!_passwordHashes.TryGetValue(UnifiedPasswordKey, out string? h) || string.IsNullOrEmpty(h))
            {
                unifiedHash = HashPassword(DefaultInitialContentPassword);
            }
            else
            {
                unifiedHash = h;
            }
        }
        finally
        {
            _lock.Release();
        }

        return VerifyPasswordHash(password, unifiedHash);
    }

    /// <inheritdoc />
    public async Task ProtectFolderAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderPath);

        await EnsureLoadedAsync(cancellationToken);

        string normalized = NormalizePath(folderPath);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            string unifiedHash = _passwordHashes.TryGetValue(UnifiedPasswordKey, out var h) && !string.IsNullOrEmpty(h)
                ? h
                : HashPassword(DefaultInitialContentPassword);

            _passwordHashes[normalized] = unifiedHash;
            await SaveToFileAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }

        PasswordSettingsChanged?.Invoke();
    }

    /// <inheritdoc />
    public async Task<(int preserved, int remapped, int removed)> UpdateLessonsRootAsync(string oldRootPath, string newRootPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newRootPath);
        string normOldRoot = Path.GetFullPath(string.IsNullOrWhiteSpace(oldRootPath) ? _lessonsRootPath : oldRootPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normNewRoot = Path.GetFullPath(newRootPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        await EnsureLoadedAsync(cancellationToken);

        int preserved = 0;
        int remapped = 0;
        int removed = 0;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (normOldRoot.Equals(normNewRoot, StringComparison.OrdinalIgnoreCase))
            {
                return (preserved, remapped, removed);
            }

            var updatedHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (key, hash) in _passwordHashes)
            {
                if (key.Equals(UnifiedPasswordKey, StringComparison.OrdinalIgnoreCase))
                {
                    updatedHashes[UnifiedPasswordKey] = hash;
                    continue;
                }

                // 1. קביעת הנתיב הפיזי המקורי של התיקייה
                string physicalPath;
                if (string.IsNullOrEmpty(key))
                {
                    physicalPath = normOldRoot;
                }
                else if (Path.IsPathRooted(key))
                {
                    physicalPath = Path.GetFullPath(key).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                }
                else
                {
                    physicalPath = Path.GetFullPath(Path.Combine(normOldRoot, key.Replace('/', Path.DirectorySeparatorChar)))
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                }

                // מקרה א': הנתיב הפיזי של התיקייה נמצא בתוך השורש החדש ובאמת קיים
                bool isNewRoot = physicalPath.Equals(normNewRoot, StringComparison.OrdinalIgnoreCase);
                bool isSubOfNew = physicalPath.StartsWith(normNewRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

                if ((isNewRoot || isSubOfNew) && Directory.Exists(physicalPath))
                {
                    string newKey = isNewRoot
                        ? string.Empty
                        : physicalPath[(normNewRoot.Length + 1)..].Replace('\\', '/').Trim('/');

                    updatedHashes[newKey] = hash;
                    if (newKey.Equals(key, StringComparison.OrdinalIgnoreCase))
                    {
                        preserved++;
                    }
                    else
                    {
                        remapped++;
                    }
                    continue;
                }

                // מקרה ב': התיקייה אינה בתוך השורש החדש, אך קיים מבנה תואם יחסי בתוך השורש החדש
                // (למשל: העתקת כל תיקיית השיעורים מכונן C לכונן D)
                if (!string.IsNullOrEmpty(key) && !Path.IsPathRooted(key))
                {
                    string candidateInNewRoot = Path.Combine(normNewRoot, key.Replace('/', Path.DirectorySeparatorChar));
                    if (Directory.Exists(candidateInNewRoot))
                    {
                        string normalizedKey = key.Replace('\\', '/').Trim('/');
                        updatedHashes[normalizedKey] = hash;
                        preserved++;
                        continue;
                    }
                }

                // מקרה ג': התיקייה נמצאת מחוץ לשורש החדש ואינה קיימת בו - הסרה מקובץ הסיסמאות
                removed++;
            }

            _passwordHashes = updatedHashes;
            _lessonsRootPath = normNewRoot;
            await SaveToFileAsync(cancellationToken);

            PasswordSettingsChanged?.Invoke();
            return (preserved, remapped, removed);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// מגבב סיסמה באמצעות PBKDF2-HMAC-SHA256 עם Salt אקראי קריפטוגרפי.
    /// פורמט הפלט: $pbkdf2-sha256$i={iterations}${salt_b64}${hash_b64}
    /// </summary>
    public static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password: Encoding.UTF8.GetBytes(password),
            salt: salt,
            iterations: Iterations,
            hashAlgorithm: Algorithm,
            outputLength: HashSizeBytes);

        return $"$pbkdf2-sha256$i={Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>
    /// מאמת סיסמה גלויה מול מחרוזת הגיבוב המאובטחת בהשוואה קבועת-זמן (Constant-Time) למניעת Timing Attacks.
    /// </summary>
    public static bool VerifyPasswordHash(string password, string storedHashString)
    {
        if (string.IsNullOrWhiteSpace(storedHashString))
            return false;

        string[] parts = storedHashString.Split('$');
        // מצופה: ["", "pbkdf2-sha256", "i=100000", "<salt>", "<hash>"]
        if (parts.Length != 5 || parts[1] != "pbkdf2-sha256")
            return false;

        if (!parts[2].StartsWith("i=") || !int.TryParse(parts[2][2..], out int iterations))
            return false;

        byte[] salt = Convert.FromBase64String(parts[3]);
        byte[] expectedHash = Convert.FromBase64String(parts[4]);

        byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
            password: Encoding.UTF8.GetBytes(password),
            salt: salt,
            iterations: iterations,
            hashAlgorithm: Algorithm,
            outputLength: expectedHash.Length);

        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    /// <summary>
    /// מאתר האם הנתיב או אחד מאבותיו מוגן בסיסמה, ומחזיר את הרשומה הקרובה ביותר.
    /// </summary>
    private KeyValuePair<string, string>? FindProtectionEntry(string normalizedPath)
    {
        string current = normalizedPath;
        while (!string.IsNullOrEmpty(current))
        {
            if (!current.Equals(UnifiedPasswordKey, StringComparison.OrdinalIgnoreCase) &&
                _passwordHashes.TryGetValue(current, out string? hash))
            {
                return new KeyValuePair<string, string>(current, hash);
            }

            int lastSlash = current.LastIndexOf('/');
            current = lastSlash > 0 ? current[..lastSlash] : string.Empty;
        }

        // בדיקה גם לשורש הריק אם הוגדר
        if (_passwordHashes.TryGetValue(string.Empty, out string? rootHash))
        {
            return new KeyValuePair<string, string>(string.Empty, rootHash);
        }

        return null;
    }

    /// <summary>
    /// מנרמל נתיב לנתיב יחסי תקני עם סלאשים קדמיים וללא סלאש מוביל/סוגר.
    /// </summary>
    internal string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string normalized = path.Trim();

        // אם הנתיב מלא ומתחיל ב-LessonsRoot עם מפריד נתיב תקין, מחלצים נתיב יחסי
        if (!string.IsNullOrWhiteSpace(_lessonsRootPath))
        {
            string root = _lessonsRootPath.TrimEnd('\\', '/');
            if (normalized.Equals(root, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            if (normalized.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized[(root.Length + 1)..];
            }
        }

        normalized = normalized.Replace('\\', '/');
        normalized = normalized.Trim('/');

        return normalized;
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_isLoaded)
            return;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_isLoaded)
                return;

            string bakPath = _storageFilePath + ".bak";
            Dictionary<string, string>? data = null;

            if (File.Exists(_storageFilePath))
            {
                try
                {
                    var fileInfo = new FileInfo(_storageFilePath);
                    if (fileInfo.Length > 0)
                    {
                        string json = await File.ReadAllTextAsync(_storageFilePath, cancellationToken);
                        data = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                    }
                }
                catch
                {
                    // קובץ פגום — ננסה לשחזר מהגיבוי
                }
            }

            // שחזור מקובץ .bak אם הקובץ הראשי פגום או ריק
            if (data == null && File.Exists(bakPath))
            {
                try
                {
                    var bakInfo = new FileInfo(bakPath);
                    if (bakInfo.Length > 0)
                    {
                        string bakJson = await File.ReadAllTextAsync(bakPath, cancellationToken);
                        data = JsonSerializer.Deserialize<Dictionary<string, string>>(bakJson);
                        if (data != null)
                        {
                            try { File.Copy(bakPath, _storageFilePath, overwrite: true); } catch { }
                        }
                    }
                }
                catch { }
            }

            if (data != null)
            {
                _passwordHashes = new Dictionary<string, string>(data, StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                _passwordHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            if (!_passwordHashes.ContainsKey(UnifiedPasswordKey))
            {
                _passwordHashes[UnifiedPasswordKey] = HashPassword(DefaultInitialContentPassword);
                await SaveToFileAsync(cancellationToken);
            }

            _isLoaded = true;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task SaveToFileAsync(CancellationToken cancellationToken)
    {
        string? dir = Path.GetDirectoryName(_storageFilePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string bakPath = _storageFilePath + ".bak";
        if (File.Exists(_storageFilePath))
        {
            try
            {
                var fileInfo = new FileInfo(_storageFilePath);
                if (fileInfo.Length > 0)
                {
                    File.Copy(_storageFilePath, bakPath, overwrite: true);
                }
            }
            catch { }
        }

        var options = new JsonSerializerOptions { WriteIndented = true };
        string json = JsonSerializer.Serialize(_passwordHashes, options);
        string tempPath = _storageFilePath + ".tmp";
        await File.WriteAllTextAsync(tempPath, json, cancellationToken);
        File.Move(tempPath, _storageFilePath, overwrite: true);
    }
}
