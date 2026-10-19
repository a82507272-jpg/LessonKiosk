using Xunit;

namespace LessonKiosk.Tests.Ui.Infrastructure;

[CollectionDefinition("UI", DisableParallelization = true)]
public class UiTestCollection : ICollectionFixture<PlaywrightFixture>
{
    // Defines the xUnit collection to serialize UI test execution
    // and share a single headless browser instance across all test classes.
}
