using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Xml.Linq;

namespace LessonKiosk.Core.Services;

/// <summary>
/// קורא ומפענח מסמכי Word (.docx) ישירות מתוך ארכיון ה-OpenXML התקני.
/// אינו דורש התקנה של Microsoft Office ואינו תלוי בספריות צד-שלישי.
/// </summary>
public static class DocxAnnouncementReader
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    /// <summary>
    /// מחלץ טקסט מעוצב ב-HTML מתוך קובץ DOCX לפי הנתיב.
    /// </summary>
    public static string ReadToHtml(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("קובץ ה-Word לא נמצא.", filePath);

        using var stream = File.OpenRead(filePath);
        return ReadToHtml(stream);
    }

    /// <summary>
    /// מחלץ טקסט מעוצב ב-HTML מתוך זרם קובץ DOCX.
    /// </summary>
    public static string ReadToHtml(Stream docxStream)
    {
        using var archive = new ZipArchive(docxStream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.GetEntry("word/document.xml");
        if (entry == null)
        {
            return string.Empty;
        }

        using var entryStream = entry.Open();
        var xDoc = XDocument.Load(entryStream);
        var body = xDoc.Descendants(W + "body").FirstOrDefault();
        if (body == null)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();

        foreach (var element in body.Elements())
        {
            if (element.Name == W + "p")
            {
                var paragraphHtml = ProcessParagraph(element);
                if (!string.IsNullOrWhiteSpace(paragraphHtml))
                {
                    sb.AppendLine(paragraphHtml);
                }
            }
            else if (element.Name == W + "tbl")
            {
                var tableHtml = ProcessTable(element);
                if (!string.IsNullOrWhiteSpace(tableHtml))
                {
                    sb.AppendLine(tableHtml);
                }
            }
        }

        return sb.ToString().Trim();
    }

    private static string ProcessParagraph(XElement p)
    {
        // בדיקת סגנון כותרת
        string tag = "p";
        var pStyle = p.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val")?.Value;
        if (!string.IsNullOrEmpty(pStyle))
        {
            if (pStyle.StartsWith("Heading1", StringComparison.OrdinalIgnoreCase) || pStyle == "1")
                tag = "h3";
            else if (pStyle.StartsWith("Heading2", StringComparison.OrdinalIgnoreCase) || pStyle == "2")
                tag = "h4";
            else if (pStyle.StartsWith("Heading3", StringComparison.OrdinalIgnoreCase) || pStyle == "3")
                tag = "h5";
        }

        // בדיקה האם זו רשימה
        bool isListItem = p.Element(W + "pPr")?.Element(W + "numPr") != null;

        var sb = new StringBuilder();
        foreach (var child in p.Elements())
        {
            if (child.Name == W + "r")
            {
                sb.Append(ProcessRun(child));
            }
            else if (child.Name == W + "hyperlink")
            {
                foreach (var r in child.Elements(W + "r"))
                {
                    sb.Append(ProcessRun(r));
                }
            }
        }

        var inner = sb.ToString().Trim();
        if (string.IsNullOrEmpty(inner))
            return string.Empty;

        if (isListItem)
        {
            return $"<div class=\"announcement-list-item\">• {inner}</div>";
        }

        return $"<{tag}>{inner}</{tag}>";
    }

    private static string ProcessRun(XElement r)
    {
        var rPr = r.Element(W + "rPr");
        bool isBold = IsFormattingActive(rPr?.Element(W + "b"));
        bool isItalic = IsFormattingActive(rPr?.Element(W + "i"));
        bool isUnderline = IsFormattingActive(rPr?.Element(W + "u"));

        var sb = new StringBuilder();
        foreach (var item in r.Elements())
        {
            if (item.Name == W + "t")
            {
                sb.Append(WebUtility.HtmlEncode(item.Value));
            }
            else if (item.Name == W + "br")
            {
                sb.Append("<br/>");
            }
            else if (item.Name == W + "tab")
            {
                sb.Append("&nbsp;&nbsp;&nbsp;&nbsp;");
            }
        }

        var text = sb.ToString();
        if (string.IsNullOrEmpty(text)) return string.Empty;

        if (isBold) text = $"<strong>{text}</strong>";
        if (isItalic) text = $"<em>{text}</em>";
        if (isUnderline) text = $"<u>{text}</u>";

        return text;
    }

    private static bool IsFormattingActive(XElement? element)
    {
        if (element == null) return false;
        var val = element.Attribute(W + "val")?.Value;
        if (val == null) return true;
        return val != "0" &&
               !val.Equals("false", StringComparison.OrdinalIgnoreCase) &&
               !val.Equals("off", StringComparison.OrdinalIgnoreCase);
    }

    private static string ProcessTable(XElement tbl)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<table class=\"announcement-table\">");
        foreach (var tr in tbl.Elements(W + "tr"))
        {
            sb.AppendLine("  <tr>");
            foreach (var tc in tr.Elements(W + "tc"))
            {
                var cellTexts = tc.Elements(W + "p")
                    .Select(ProcessParagraph)
                    .Where(s => !string.IsNullOrWhiteSpace(s));
                sb.AppendLine($"    <td>{string.Join(" ", cellTexts)}</td>");
            }
            sb.AppendLine("  </tr>");
        }
        sb.AppendLine("</table>");
        return sb.ToString();
    }
}
