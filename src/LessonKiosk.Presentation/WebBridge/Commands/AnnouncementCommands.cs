using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Presentation.WebBridge.Commands;

/// <summary>
/// פקודת מנהל לפתיחת חלון בחירת קובץ הודעת מערכת (OpenFileDialog)
/// תומך בתמונות, TXT, Markdown ומסמכי Word (.docx).
/// </summary>
public class PickAnnouncementFileCommand : IWebCommand
{
    public string Action => "pickAnnouncementFile";
    public bool RequiresAdmin => true;

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string? selectedFilePath = null;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.HasShutdownStarted)
        {
            dispatcher.Invoke(() =>
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "בחר קובץ להודעת מערכת במסך הפתיחה",
                    Filter = "כל הקבצים הנתמכים (*.jpg;*.jpeg;*.png;*.webp;*.txt;*.md;*.docx)|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif;*.txt;*.md;*.docx|תמונות (*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif|טקסט ומרקדאון (*.txt;*.md)|*.txt;*.md|מסמכי Word (*.docx)|*.docx|כל הקבצים (*.*)|*.*",
                    CheckFileExists = true
                };

                var mainWindow = Application.Current?.MainWindow;
                if (dialog.ShowDialog(mainWindow) == true)
                {
                    selectedFilePath = dialog.FileName;
                }
            });
        }

        if (string.IsNullOrWhiteSpace(selectedFilePath) || !File.Exists(selectedFilePath))
        {
            return Task.FromResult<object?>(new { success = false, cancelled = true });
        }

        try
        {
            var processed = ProcessAnnouncementFile(selectedFilePath);
            return Task.FromResult<object?>(new
            {
                success = true,
                filePath = selectedFilePath,
                fileName = Path.GetFileName(selectedFilePath),
                fileType = processed.type,
                content = processed.content,
                isHtml = processed.isHtml
            });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object?>(new
            {
                success = false,
                error = $"שגיאה בקריאת הקובץ: {ex.Message}"
            });
        }
    }

    public static (string type, string content, bool isHtml) ProcessAnnouncementFile(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists)
        {
            throw new FileNotFoundException($"הקובץ לא נמצא: {filePath}");
        }

        var ext = fileInfo.Extension?.ToLowerInvariant() ?? "";

        // בדיקת סף גודל קובץ: עד 10MB לתמונות ו-5MB למסמכים וטקסט
        const long maxImageBytes = 10 * 1024 * 1024;
        const long maxDocBytes = 5 * 1024 * 1024;

        bool isImage = ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif";
        long maxAllowed = isImage ? maxImageBytes : maxDocBytes;
        int maxAllowedMb = isImage ? 10 : 5;

        if (fileInfo.Length > maxAllowed)
        {
            throw new InvalidOperationException($"גודל קובץ ההודעה ({fileInfo.Length / (1024 * 1024.0):F1}MB) חורג מהמגבלה המותרת (עד {maxAllowedMb}MB).");
        }

        switch (ext)
        {
            case ".png":
            case ".jpg":
            case ".jpeg":
            case ".webp":
            case ".bmp":
            case ".gif":
            {
                var mime = ext switch
                {
                    ".png" => "image/png",
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".webp" => "image/webp",
                    ".gif" => "image/gif",
                    _ => "image/png"
                };
                var bytes = File.ReadAllBytes(filePath);
                var base64 = Convert.ToBase64String(bytes);
                var dataUri = $"data:{mime};base64,{base64}";
                return ("image", dataUri, false);
            }

            case ".docx":
            {
                var html = DocxAnnouncementReader.ReadToHtml(filePath);
                return ("docx", html, true);
            }

            case ".md":
            {
                var text = File.ReadAllText(filePath, Encoding.UTF8);
                var html = ConvertMarkdownToHtml(text);
                return ("markdown", html, true);
            }

            case ".txt":
            default:
            {
                var text = File.ReadAllText(filePath, Encoding.UTF8);
                var lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
                var sb = new StringBuilder();
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        sb.Append("<br/>");
                    }
                    else
                    {
                        sb.Append($"<p>{WebUtility.HtmlEncode(line)}</p>");
                    }
                }
                return ("text", sb.ToString(), true);
            }
        }
    }

    private static string ConvertMarkdownToHtml(string md)
    {
        if (string.IsNullOrWhiteSpace(md)) return string.Empty;

        var lines = md.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var sb = new StringBuilder();

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
            {
                sb.Append("<br/>");
                continue;
            }

            if (line.StartsWith("### "))
            {
                sb.Append($"<h5>{FormatInlineMd(line.Substring(4))}</h5>");
            }
            else if (line.StartsWith("## "))
            {
                sb.Append($"<h4>{FormatInlineMd(line.Substring(3))}</h4>");
            }
            else if (line.StartsWith("# "))
            {
                sb.Append($"<h3>{FormatInlineMd(line.Substring(2))}</h3>");
            }
            else if (line.StartsWith("- ") || line.StartsWith("* "))
            {
                sb.Append($"<div class=\"announcement-list-item\">• {FormatInlineMd(line.Substring(2))}</div>");
            }
            else
            {
                sb.Append($"<p>{FormatInlineMd(line)}</p>");
            }
        }

        return sb.ToString();
    }

    private static string FormatInlineMd(string text)
    {
        var encoded = WebUtility.HtmlEncode(text);
        // **bold**
        encoded = Regex.Replace(encoded, @"\*\*(.+?)\*\*", "<strong>$1</strong>");
        // *italic*
        encoded = Regex.Replace(encoded, @"\*(.+?)\*", "<em>$1</em>");
        return encoded;
    }
}
