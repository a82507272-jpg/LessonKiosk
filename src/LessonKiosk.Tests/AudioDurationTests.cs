using System.IO;
using System.Text;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Core.Utilities;
using Xunit;

namespace LessonKiosk.Tests;

public class AudioDurationTests : IDisposable
{
    private readonly string _tempDir;

    public AudioDurationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "LessonKioskAudioTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    [Fact]
    public void FormatDuration_UnderOneHour_FormatsMmSs()
    {
        Assert.Equal("00:00", AudioDurationHelper.FormatDuration(TimeSpan.Zero));
        Assert.Equal("00:42", AudioDurationHelper.FormatDuration(TimeSpan.FromSeconds(42)));
        Assert.Equal("05:15", AudioDurationHelper.FormatDuration(TimeSpan.FromSeconds(315)));
        Assert.Equal("59:59", AudioDurationHelper.FormatDuration(TimeSpan.FromSeconds(3599)));
    }

    [Fact]
    public void FormatDuration_OverOneHour_FormatsHhMmSs()
    {
        Assert.Equal("1:00:00", AudioDurationHelper.FormatDuration(TimeSpan.FromHours(1)));
        Assert.Equal("1:15:30", AudioDurationHelper.FormatDuration(new TimeSpan(1, 15, 30)));
        Assert.Equal("2:05:04", AudioDurationHelper.FormatDuration(new TimeSpan(2, 5, 4)));
    }

    [Fact]
    public void GetDuration_NonExistentOrInvalid_ReturnsNull()
    {
        Assert.Null(AudioDurationHelper.GetDuration(null!));
        Assert.Null(AudioDurationHelper.GetDuration(string.Empty));
        Assert.Null(AudioDurationHelper.GetDuration(Path.Combine(_tempDir, "missing.mp3")));

        string textFile = Path.Combine(_tempDir, "fake.mp3");
        File.WriteAllText(textFile, "This is not an audio file");
        Assert.Null(AudioDurationHelper.GetDuration(textFile));
    }

    [Fact]
    public void GetDuration_SynthesizedWavFile_CalculatesAccurateDuration()
    {
        string wavPath = Path.Combine(_tempDir, "sample_10sec.wav");
        CreateMockWavFile(wavPath, sampleRate: 44100, channels: 2, bitsPerSample: 16, durationSeconds: 10);

        var duration = AudioDurationHelper.GetDuration(wavPath);
        Assert.NotNull(duration);
        Assert.InRange(duration.Value.TotalSeconds, 9.9, 10.1);
        Assert.Equal("00:10", AudioDurationHelper.FormatDuration(duration.Value));
    }

    [Fact]
    public void LessonFile_FormattedDuration_ReflectsDurationProperty()
    {
        var fileWithDuration = new LessonFile
        {
            FileName = "test.mp3",
            Duration = TimeSpan.FromSeconds(125)
        };
        Assert.Equal("02:05", fileWithDuration.FormattedDuration);

        var fileWithoutDuration = new LessonFile
        {
            FileName = "noduration.mp3",
            Duration = null
        };
        Assert.Equal("--", fileWithoutDuration.FormattedDuration);
    }

    private static void CreateMockWavFile(string path, int sampleRate, short channels, short bitsPerSample, int durationSeconds)
    {
        int byteRate = sampleRate * channels * (bitsPerSample / 8);
        short blockAlign = (short)(channels * (bitsPerSample / 8));
        int dataSize = byteRate * durationSeconds;

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        // RIFF header
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataSize);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));

        // fmt subchunk
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16); // Subchunk1Size for PCM
        bw.Write((short)1); // AudioFormat = 1 (PCM)
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write(bitsPerSample);

        // data subchunk
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataSize);
        bw.Write(new byte[dataSize]); // Silence
    }

    [Fact]
    public async Task BrowseFolderCommand_ReturnsDurationProperty_ForUsbFiles()
    {
        string subDir = Path.Combine(_tempDir, "usb_test");
        Directory.CreateDirectory(subDir);
        string wavPath = Path.Combine(subDir, "test_lesson.wav");
        CreateMockWavFile(wavPath, sampleRate: 44100, channels: 1, bitsPerSample: 16, durationSeconds: 5);

        var pwdService = new FolderPasswordService(Path.Combine(_tempDir, "passwords.json"), _tempDir);
        var treeService = new FolderTreeService(pwdService, _tempDir);
        var cmd = new LessonKiosk.Presentation.WebBridge.Commands.BrowseFolderCommand(treeService, pwdService);

        var payloadJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            path = subDir,
            mode = "both",
            allowedUsbRoot = _tempDir
        });
        using var doc = System.Text.Json.JsonDocument.Parse(payloadJson);

        var result = await cmd.ExecuteAsync(doc.RootElement);
        Assert.NotNull(result);

        // Serialize and inspect files array
        string json = System.Text.Json.JsonSerializer.Serialize(result);
        using var resDoc = System.Text.Json.JsonDocument.Parse(json);
        var files = resDoc.RootElement.GetProperty("files");
        Assert.Equal(1, files.GetArrayLength());
        var fileItem = files[0];
        Assert.True(fileItem.TryGetProperty("duration", out var durProp));
        Assert.Equal("00:05", durProp.GetString());
    }
}

