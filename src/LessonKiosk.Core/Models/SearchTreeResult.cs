namespace LessonKiosk.Core.Models;

/// <summary>
/// מייצג תוצאת תיקייה שנמצאה בחיפוש.
/// </summary>
public class FolderSearchResult
{
    public string Name { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public int FileCount { get; set; }
}

/// <summary>
/// תוצאת חיפוש כוללת המכילה קבצים ותיקיות.
/// </summary>
public class SearchTreeResult
{
    public IReadOnlyList<LessonFile> Files { get; set; } = Array.Empty<LessonFile>();
    public IReadOnlyList<FolderSearchResult> Folders { get; set; } = Array.Empty<FolderSearchResult>();
}
