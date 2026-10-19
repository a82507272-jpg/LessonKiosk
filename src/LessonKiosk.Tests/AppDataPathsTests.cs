using LessonKiosk.Core;
using LessonKiosk.Core.Services;
using Xunit;

namespace LessonKiosk.Tests;

public class AppDataPathsTests
{
    [Fact]
    public void AppDataPaths_ReturnsExpectedLocalAppDataHierarchy()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string expectedBase = Path.Combine(localAppData, "LessonKiosk");
        string expectedData = Path.Combine(expectedBase, "data");

        Assert.Equal(expectedBase, AppDataPaths.GetAppBaseDirectory());
        Assert.Equal(expectedData, AppDataPaths.GetDefaultDataDirectory());
        Assert.Equal(Path.Combine(expectedData, "config"), AppDataPaths.GetDefaultConfigDirectory());
        Assert.Equal(Path.Combine(expectedData, "lessons"), AppDataPaths.GetDefaultLessonsDirectory());
        Assert.Equal(Path.Combine(expectedData, "pending"), AppDataPaths.GetDefaultPendingDirectory());
        Assert.Equal(Path.Combine(expectedData, "logs"), AppDataPaths.GetDefaultLogsDirectory());
        Assert.Equal(Path.Combine(expectedData, "config", "test.json"), AppDataPaths.GetDefaultConfigPath("test.json"));
    }

    [Fact]
    public void DefaultConstructors_FallBackToAppDataPaths()
    {
        string expectedLessons = Path.GetFullPath(AppDataPaths.GetDefaultLessonsDirectory());

        string cleanConfigPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "config.json");
        var configService = new ConfigService(cleanConfigPath);
        var folderPasswordService = new FolderPasswordService();
        var lessonsPathProvider = new LessonsPathProvider(configService, folderPasswordService);

        Assert.Equal(expectedLessons, Path.GetFullPath(lessonsPathProvider.CurrentLessonsRoot));
    }
}
