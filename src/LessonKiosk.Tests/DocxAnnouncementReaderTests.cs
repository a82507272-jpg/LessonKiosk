using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using LessonKiosk.Core.Services;
using Xunit;

namespace LessonKiosk.Tests;

public class DocxAnnouncementReaderTests
{
    [Fact]
    public void ReadToHtml_ExtractsParagraphsAndBoldFormattingCorrectly()
    {
        // Arrange: יצירת קובץ DOCX תקני בזיכרון
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var docEntry = archive.CreateEntry("word/document.xml");
            using var entryStream = docEntry.Open();
            using var writer = new StreamWriter(entryStream, Encoding.UTF8);
            
            writer.Write(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<w:document xmlns:w=""http://schemas.openxmlformats.org/wordprocessingml/2006/main"">
  <w:body>
    <w:p>
      <w:pPr>
        <w:pStyle w:val=""Heading1""/>
      </w:pPr>
      <w:r>
        <w:t>הודעה חשובה לציבור</w:t>
      </w:r>
    </w:p>
    <w:p>
      <w:r>
        <w:rPr>
          <w:b/>
        </w:rPr>
        <w:t>שימו לב:</w:t>
      </w:r>
      <w:r>
        <w:t> השיעור יתקיים במועדו.</w:t>
      </w:r>
    </w:p>
  </w:body>
</w:document>");
        }

        memoryStream.Position = 0;

        // Act
        var html = DocxAnnouncementReader.ReadToHtml(memoryStream);

        // Assert
        Assert.NotNull(html);
        Assert.Contains("<h3>הודעה חשובה לציבור</h3>", html);
        Assert.Contains("<strong>שימו לב:</strong>", html);
        Assert.Contains("השיעור יתקיים במועדו.", html);
    }

    [Fact]
    public void ReadToHtml_WithExplicitValZeroOrFalse_DoesNotApplyBoldOrItalicFormatting()
    {
        // Arrange
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var docEntry = archive.CreateEntry("word/document.xml");
            using var entryStream = docEntry.Open();
            using var writer = new StreamWriter(entryStream, Encoding.UTF8);

            writer.Write(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<w:document xmlns:w=""http://schemas.openxmlformats.org/wordprocessingml/2006/main"">
  <w:body>
    <w:p>
      <w:r>
        <w:rPr>
          <w:b w:val=""0""/>
          <w:i w:val=""false""/>
          <w:u w:val=""off""/>
        </w:rPr>
        <w:t>טקסט רגיל ללא הדגשה</w:t>
      </w:r>
    </w:p>
  </w:body>
</w:document>");
        }

        memoryStream.Position = 0;

        // Act
        var html = DocxAnnouncementReader.ReadToHtml(memoryStream);

        // Assert
        Assert.NotNull(html);
        Assert.DoesNotContain("<strong>", html);
        Assert.DoesNotContain("<em>", html);
        Assert.DoesNotContain("<u>", html);
        Assert.Contains("טקסט רגיל ללא הדגשה", html);
    }
}
