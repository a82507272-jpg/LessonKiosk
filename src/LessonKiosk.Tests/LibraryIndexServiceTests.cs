using LessonKiosk.Core.Services;
using Xunit;

namespace LessonKiosk.Tests;

public class LibraryIndexServiceTests : IDisposable
{
    private readonly string _root;
    private readonly string _lessonsDir;
    private readonly string _configDir;
    private readonly string _indexFile;

    public LibraryIndexServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "LibraryIndexTests_" + Guid.NewGuid().ToString("N"));
        _lessonsDir = Path.Combine(_root, "Lessons");
        _configDir = Path.Combine(_root, "Config");
        _indexFile = Path.Combine(_configDir, "lessons_index.json");
        Directory.CreateDirectory(_lessonsDir);
        Directory.CreateDirectory(_configDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { }
    }

    [Fact]
    public async Task RebuildAsync_ComputesCumulativeSizesForSupportedAudioAndDocumentsOnly()
    {
        string sub = Path.Combine(_lessonsDir, "Parent", "Child");
        Directory.CreateDirectory(sub);

        File.WriteAllBytes(Path.Combine(_lessonsDir, "Parent", "a.mp3"), new byte[100]);
        File.WriteAllBytes(Path.Combine(sub, "b.pdf"), new byte[250]);
        File.WriteAllBytes(Path.Combine(sub, "ignored.txt"), new byte[999]);

        var pwdService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var pathProvider = new SimpleLessonsPathProvider(_lessonsDir);
        using var index = new LibraryIndexService(pwdService, pathProvider, _indexFile);

        await index.RebuildAsync(_lessonsDir);

        Assert.True(index.TryGetFolderStats("Parent/Child", out long childSize, out int childCount));
        Assert.Equal(250, childSize);
        Assert.Equal(1, childCount);

        Assert.True(index.TryGetFolderStats("Parent", out long parentSize, out int parentCount));
        Assert.Equal(350, parentSize);
        Assert.Equal(2, parentCount);
    }

    [Fact]
    public async Task PruneProtectedFoldersAsync_RemovesProtectedEntriesAndUpdatesAncestors()
    {
        string pub = Path.Combine(_lessonsDir, "Root", "Public");
        string sec = Path.Combine(_lessonsDir, "Root", "Secret");
        Directory.CreateDirectory(pub);
        Directory.CreateDirectory(sec);

        File.WriteAllBytes(Path.Combine(pub, "open.mp3"), new byte[120]);
        File.WriteAllBytes(Path.Combine(sec, "hidden.mp3"), new byte[400]);

        var pwdService = new FolderPasswordService(Path.Combine(_configDir, "pwd2.json"), _lessonsDir);
        var pathProvider = new SimpleLessonsPathProvider(_lessonsDir);
        using var index = new LibraryIndexService(pwdService, pathProvider, _indexFile);

        await index.RebuildAsync(_lessonsDir);
        Assert.True(index.TryGetFolderStats("Root", out long beforeSize, out int beforeCount));
        Assert.Equal(520, beforeSize);
        Assert.Equal(2, beforeCount);

        await pwdService.ProtectFolderAsync("Root/Secret");
        await index.PruneProtectedFoldersAsync();

        Assert.False(index.TryGetFolderStats("Root/Secret", out _, out _));
        Assert.True(index.TryGetFolderStats("Root", out long afterSize, out int afterCount));
        Assert.Equal(120, afterSize);
        Assert.Equal(1, afterCount);
        Assert.Empty(index.Search("hidden").Files);
    }

    [Fact]
    public async Task ApplyPathChangeAsync_UpdatesSizesIncrementallyOnCreateAndDelete()
    {
        string folder = Path.Combine(_lessonsDir, "Shiurim");
        Directory.CreateDirectory(folder);
        string f1 = Path.Combine(folder, "one.mp3");
        string f2 = Path.Combine(folder, "two.docx");
        File.WriteAllBytes(f1, new byte[100]);

        var pwdService = new FolderPasswordService(Path.Combine(_configDir, "pwd3.json"), _lessonsDir);
        var pathProvider = new SimpleLessonsPathProvider(_lessonsDir);
        using var index = new LibraryIndexService(pwdService, pathProvider, _indexFile);

        await index.RebuildAsync(_lessonsDir);
        Assert.True(index.TryGetFolderStats("Shiurim", out long s1, out int c1));
        Assert.Equal(100, s1);
        Assert.Equal(1, c1);

        File.WriteAllBytes(f2, new byte[300]);
        await index.ApplyPathChangeAsync(f2, WatcherChangeTypes.Created);
        Assert.True(index.TryGetFolderStats("Shiurim", out long s2, out int c2));
        Assert.Equal(400, s2);
        Assert.Equal(2, c2);

        File.Delete(f1);
        await index.ApplyPathChangeAsync(f1, WatcherChangeTypes.Deleted);
        Assert.True(index.TryGetFolderStats("Shiurim", out long s3, out int c3));
        Assert.Equal(300, s3);
        Assert.Equal(1, c3);
    }
}
