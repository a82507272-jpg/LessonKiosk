using System.IO;
using System.Text;

namespace LessonKiosk.Core.Utilities;

/// <summary>
/// מחלקת עזר לחילוץ ועיצוב משך שמע עבור קובצי שיעורים.
/// כוללת פענוח בינארי מהיר של כותרות WAV ו-MP3 עם מנגנון גיבוי לשירותי Windows Shell.
/// </summary>
public static class AudioDurationHelper
{
    private static int _shellDurationColIndex = -1;
    private static readonly object _shellLock = new();

    /// <summary>
    /// מחלץ את משך השמע מקובץ. מחזיר null אם הקובץ אינו קיים, אינו שמע או שארעה שגיאה.
    /// ברירת המחדל מפעילה פענוח בינארי מהיר בלבד (WAV ו-MP3) ללא חסימת תהליכים או קריאות COM כבדות.
    /// </summary>
    public static TimeSpan? GetDuration(string filePath, bool allowShellFallback = false)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }

        try
        {
            // 1. נתיב מהיר: בדיקה ופענוח כותרת RIFF / WAV
            var wavDuration = ProbeWavDuration(filePath);
            if (wavDuration.HasValue && wavDuration.Value.TotalSeconds > 0)
            {
                return wavDuration;
            }

            // 2. נתיב מהיר: בדיקה ופענוח כותרת MP3 (כולל תגי ID3v2 ו-Xing/VBR/CBR)
            var mp3Duration = ProbeMp3Duration(filePath);
            if (mp3Duration.HasValue && mp3Duration.Value.TotalSeconds > 0)
            {
                return mp3Duration;
            }

            // 3. נתיב גיבוי: Windows Shell (תומך בכל סוגי המדיה המותקנים ב-Windows כולל WMA, M4A, FLAC, AAC)
            // מופעל אך ורק אם allowShellFallback = true כדי למנוע קיפאון בסריקות תיקיות מרובות קבצים
            if (allowShellFallback)
            {
                var shellDuration = ProbeShellDuration(filePath);
                if (shellDuration.HasValue && shellDuration.Value.TotalSeconds > 0)
                {
                    return shellDuration;
                }
            }
        }
        catch
        {
            // בלימת שגיאות למניעת הפרעה לסריקת תיקיות
        }

        return null;
    }

    /// <summary>
    /// מעצב את משך השמע למחרוזת קריאה (לדוגמה: "05:42" או "01:15:30").
    /// </summary>
    public static string FormatDuration(TimeSpan ts)
    {
        if (ts.TotalSeconds <= 0)
        {
            return "00:00";
        }

        if (ts.TotalHours >= 1)
        {
            return string.Format("{0}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
        }

        return string.Format("{0:D2}:{1:D2}", ts.Minutes, ts.Seconds);
    }

    /// <summary>
    /// פענוח כותרת WAV (RIFF/WAVE).
    /// </summary>
    private static TimeSpan? ProbeWavDuration(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < 44) return null;

            using var br = new BinaryReader(fs);
            byte[] riff = br.ReadBytes(4);
            if (riff.Length < 4 || riff[0] != 'R' || riff[1] != 'I' || riff[2] != 'F' || riff[3] != 'F')
                return null;

            br.ReadInt32(); // File size - 8
            byte[] wave = br.ReadBytes(4);
            if (wave.Length < 4 || wave[0] != 'W' || wave[1] != 'A' || wave[2] != 'V' || wave[3] != 'E')
                return null;

            int byteRate = 0;
            long dataSize = 0;

            while (fs.Position < fs.Length - 8)
            {
                byte[] chunkIdBytes = br.ReadBytes(4);
                int chunkSize = br.ReadInt32();
                if (chunkIdBytes.Length < 4) break;

                string chunkId = Encoding.ASCII.GetString(chunkIdBytes);

                if (chunkId.Equals("fmt ", StringComparison.OrdinalIgnoreCase))
                {
                    if (chunkSize < 16) break;
                    br.ReadInt16(); // audioFormat
                    br.ReadInt16(); // numChannels
                    br.ReadInt32(); // sampleRate
                    byteRate = br.ReadInt32();
                    int remainder = chunkSize - 12;
                    if (remainder > 0 && fs.Position + remainder <= fs.Length)
                    {
                        fs.Seek(remainder, SeekOrigin.Current);
                    }
                }
                else if (chunkId.Equals("data", StringComparison.OrdinalIgnoreCase))
                {
                    dataSize = chunkSize;
                    break;
                }
                else
                {
                    if (chunkSize < 0 || fs.Position + chunkSize > fs.Length) break;
                    fs.Seek(chunkSize, SeekOrigin.Current);
                }
            }

            if (byteRate > 0 && dataSize > 0)
            {
                double seconds = (double)dataSize / byteRate;
                return TimeSpan.FromSeconds(seconds);
            }
        }
        catch
        {
            // התעלמות משגיאות קובץ
        }

        return null;
    }

    /// <summary>
    /// פענוח כותרת MP3 (MPEG Audio Layer 3) כולל תמיכה ב-ID3v2, Xing/Info VBR ו-CBR.
    /// </summary>
    private static TimeSpan? ProbeMp3Duration(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < 128) return null;

            using var br = new BinaryReader(fs);

            long audioStartPos = 0;

            // בדיקת כותרת ID3v2
            byte[] id3Header = br.ReadBytes(10);
            if (id3Header.Length == 10 && id3Header[0] == 'I' && id3Header[1] == 'D' && id3Header[2] == '3')
            {
                int tagSize = ((id3Header[6] & 0x7F) << 21) |
                              ((id3Header[7] & 0x7F) << 14) |
                              ((id3Header[8] & 0x7F) << 7) |
                              (id3Header[9] & 0x7F);

                audioStartPos = 10 + tagSize;
                if (audioStartPos >= fs.Length) return null;
                fs.Seek(audioStartPos, SeekOrigin.Begin);
            }
            else
            {
                fs.Seek(0, SeekOrigin.Begin);
            }

            // איתור Frame Sync (0xFF ואחריו 3 ביטים של 1)
            byte[] buffer = new byte[8192];
            int read = fs.Read(buffer, 0, buffer.Length);
            int syncOffset = -1;

            for (int i = 0; i < read - 4; i++)
            {
                if (buffer[i] == 0xFF && (buffer[i + 1] & 0xE0) == 0xE0)
                {
                    // וידוא שלא מדובר במזהה לא חוקי
                    int mpegVer = (buffer[i + 1] >> 3) & 0x03;
                    int layer = (buffer[i + 1] >> 1) & 0x03;
                    int bitRateIdx = (buffer[i + 2] >> 4) & 0x0F;
                    int sampleRateIdx = (buffer[i + 2] >> 2) & 0x03;

                    if (mpegVer != 1 && layer != 0 && bitRateIdx != 0 && bitRateIdx != 15 && sampleRateIdx != 3)
                    {
                        syncOffset = i;
                        break;
                    }
                }
            }

            if (syncOffset < 0) return null;

            byte b1 = buffer[syncOffset + 1];
            byte b2 = buffer[syncOffset + 2];
            byte b3 = buffer[syncOffset + 3];

            int versionBits = (b1 >> 3) & 0x03;
            int layerBits = (b1 >> 1) & 0x03;
            int bitRateIndex = (b2 >> 4) & 0x0F;
            int sampleRateIndex = (b2 >> 2) & 0x03;
            int channelMode = (b3 >> 6) & 0x03;

            // טבלת Sample Rates
            int sampleRate = 0;
            if (versionBits == 3) // MPEG 1
            {
                int[] srMpeg1 = [44100, 48000, 32000];
                if (sampleRateIndex < srMpeg1.Length) sampleRate = srMpeg1[sampleRateIndex];
            }
            else if (versionBits == 2) // MPEG 2
            {
                int[] srMpeg2 = [22050, 24000, 16000];
                if (sampleRateIndex < srMpeg2.Length) sampleRate = srMpeg2[sampleRateIndex];
            }
            else if (versionBits == 0) // MPEG 2.5
            {
                int[] srMpeg25 = [11025, 12000, 8000];
                if (sampleRateIndex < srMpeg25.Length) sampleRate = srMpeg25[sampleRateIndex];
            }

            if (sampleRate <= 0) return null;

            // טבלת Bitrates עבור MPEG 1 Layer 3
            int bitRateKbps = 0;
            if (versionBits == 3 && layerBits == 1) // MPEG 1 Layer 3
            {
                int[] brL3 = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
                if (bitRateIndex < brL3.Length) bitRateKbps = brL3[bitRateIndex];
            }
            else
            {
                int[] brOther = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0];
                if (bitRateIndex < brOther.Length) bitRateKbps = brOther[bitRateIndex];
            }

            // חיפוש כותרת Xing / Info (VBR)
            int xingOffset = syncOffset + (versionBits == 3 ? (channelMode == 3 ? 21 : 36) : (channelMode == 3 ? 13 : 21));
            if (xingOffset + 8 < read)
            {
                string tag = Encoding.ASCII.GetString(buffer, xingOffset, 4);
                if (tag.Equals("Xing", StringComparison.Ordinal) || tag.Equals("Info", StringComparison.Ordinal))
                {
                    int flags = (buffer[xingOffset + 4] << 24) | (buffer[xingOffset + 5] << 16) | (buffer[xingOffset + 6] << 8) | buffer[xingOffset + 7];
                    if ((flags & 0x0001) != 0 && xingOffset + 12 < read) // Frames field present
                    {
                        int frames = (buffer[xingOffset + 8] << 24) | (buffer[xingOffset + 9] << 16) | (buffer[xingOffset + 10] << 8) | buffer[xingOffset + 11];
                        int samplesPerFrame = (layerBits == 3) ? 384 : (versionBits == 3 ? 1152 : 576);
                        if (frames > 0 && sampleRate > 0)
                        {
                            double seconds = (double)frames * samplesPerFrame / sampleRate;
                            return TimeSpan.FromSeconds(seconds);
                        }
                    }
                }
            }

            // חישוב CBR לפי גודל קובץ ו-Bitrate
            if (bitRateKbps > 0)
            {
                long audioBytes = fs.Length - audioStartPos;
                double seconds = (double)audioBytes * 8 / (bitRateKbps * 1000);
                return TimeSpan.FromSeconds(seconds);
            }
        }
        catch
        {
            // התעלמות משגיאות
        }

        return null;
    }

    /// <summary>
    /// שימוש ב-Windows Shell COM לחילוץ שדה משך זמן (מאפיין 27 - Duration/אורך).
    /// </summary>
    private static TimeSpan? ProbeShellDuration(string filePath)
    {
        try
        {
            string? dir = Path.GetDirectoryName(filePath);
            string? fileName = Path.GetFileName(filePath);
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(fileName))
                return null;

            Type? shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return null;

            dynamic? shell = Activator.CreateInstance(shellType);
            if (shell == null) return null;

            dynamic? folder = shell.Namespace(dir);
            if (folder == null) return null;

            dynamic? folderItem = folder.ParseName(fileName);
            if (folderItem == null) return null;

            int colIndex = GetOrResolveShellDurationIndex(folder);
            string? rawVal = folder.GetDetailsOf(folderItem, colIndex);

            if (!string.IsNullOrWhiteSpace(rawVal))
            {
                // ניקוי תווי כיווניות LTR/RTL מוסתרים של Windows
                string cleaned = CleanInvisibleCharacters(rawVal).Trim();
                if (TimeSpan.TryParse(cleaned, out var parsed))
                {
                    return parsed;
                }
            }
        }
        catch
        {
            // Shell חסום או אינו זמין בסביבה זו
        }

        return null;
    }

    private static int GetOrResolveShellDurationIndex(dynamic folder)
    {
        if (_shellDurationColIndex >= 0)
        {
            return _shellDurationColIndex;
        }

        lock (_shellLock)
        {
            if (_shellDurationColIndex >= 0)
            {
                return _shellDurationColIndex;
            }

            // ברירת מחדל מוכחת ב-Windows
            int detected = 27;

            try
            {
                for (int i = 0; i <= 60; i++)
                {
                    string? header = folder.GetDetailsOf(null, i);
                    if (string.IsNullOrWhiteSpace(header)) continue;

                    string cleanHeader = CleanInvisibleCharacters(header).Trim().ToLowerInvariant();
                    if (cleanHeader.Contains("אורך") || cleanHeader.Contains("duration") || cleanHeader.Contains("משך"))
                    {
                        detected = i;
                        break;
                    }
                }
            }
            catch
            {
                detected = 27;
            }

            _shellDurationColIndex = detected;
            return _shellDurationColIndex;
        }
    }

    private static string CleanInvisibleCharacters(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            // הסרת תווי בקרה וסימני כיווניות Unicode (LRM, RLM, LRE, RLE, PDF וכו')
            if (c >= 0x20 && c != 0x200E && c != 0x200F && c != 0x202A && c != 0x202B && c != 0x202C && c != 0x202D && c != 0x202E)
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
}
