using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

/// <summary>
/// Harici NuGet paketi kullanmadan yalnızca .NET 11 System.IO.Compression.ZipArchive ve
/// ECMA-376 OpenXML ile doğrudan UTF-8 kodlamalı gerçek Excel (.xlsx) dosyası üretir
/// ve kayıt sonrası ZipArchive + XDocument.Load ile otomatik bütünlük doğrulaması yapar.
/// </summary>
public static class XlsxExportService
{
    private const double MinColumnWidth = 16.0;
    private const double MaxColumnWidth = 42.0;
    private const double LineHeightPoints = 18.0;
    private const double RowVerticalPaddingPoints = 14.0;

    private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string ContentTypesNs = "http://schemas.openxmlformats.org/package/2006/content-types";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly string[] RequiredPackageEntries =
    [
        "[Content_Types].xml",
        "_rels/.rels",
        "xl/workbook.xml",
        "xl/_rels/workbook.xml.rels",
        "xl/styles.xml",
        "xl/worksheets/sheet1.xml"
    ];

    public static Task SaveToXlsxAsync(TableData table, string filePath, string sheetName = "Analiz Tablosu") =>
        Task.Run(() => SaveToXlsx(table, filePath, sheetName));

    public static void SaveToXlsx(TableData table, string filePath, string sheetName = "Analiz Tablosu")
    {
        if (table.IsEmpty)
            throw new ArgumentException("Dışa aktarılacak tablo verisi boş.", nameof(table));

        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempPath = filePath + ".tmp";
        var safeSheetName = SanitizeSheetName(sheetName);
        var colCount = Math.Max(1, table.Headers.Count);
        var totalRows = 1 + table.Rows.Count;
        var lastColRef = ToExcelColumnName(colCount);
        var fullRangeRef = $"A1:{lastColRef}{totalRows}";
        var colWidths = ComputeColumnWidths(table, colCount);

        var moved = false;
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false))
            {
                WriteXmlEntry(archive, "[Content_Types].xml", WriteContentTypesXml);
                WriteXmlEntry(archive, "_rels/.rels", WriteRootRelsXml);
                WriteXmlEntry(archive, "xl/workbook.xml", w => WriteWorkbookXml(w, safeSheetName));
                WriteXmlEntry(archive, "xl/_rels/workbook.xml.rels", WriteWorkbookRelsXml);
                WriteXmlEntry(archive, "xl/styles.xml", WriteStylesXml);
                WriteXmlEntry(archive, "xl/worksheets/sheet1.xml", w => WriteWorksheetXml(w, table, colWidths, fullRangeRef));
            }

            // Validate written package BEFORE replacing target file
            ValidateXlsxIntegrity(tempPath);
            File.Move(tempPath, filePath, overwrite: true);
            moved = true;
        }
        finally
        {
            if (!moved && File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (IOException ex)
                {
                    Debug.WriteLine($"[XlsxExportService.SaveToXlsx] Temporary file cleanup failed: {ex.Message}");
                }
                catch (UnauthorizedAccessException ex)
                {
                    Debug.WriteLine($"[XlsxExportService.SaveToXlsx] Temporary file cleanup denied: {ex.Message}");
                }
            }
        }
    }

    public static void ValidateXlsxIntegrity(string xlsxFilePath)
    {
        using var archive = ZipFile.OpenRead(xlsxFilePath);
        foreach (var entryPath in RequiredPackageEntries)
        {
            var entry = archive.GetEntry(entryPath)
                ?? throw new InvalidDataException($"XLSX bütünlük hatası: '{entryPath}' eksik.");

            using var stream = entry.Open();
            using var reader = new StreamReader(stream, Utf8NoBom, detectEncodingFromByteOrderMarks: false);
            var xmlText = reader.ReadToEnd();

            if (xmlText.Contains("encoding=\"utf-16\"", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"XLSX kodlama hatası: '{entryPath}' UTF-16 başlığı içeriyor.");

            using var strReader = new StringReader(xmlText);
            _ = XDocument.Load(strReader, LoadOptions.PreserveWhitespace);
        }
    }

    private static void WriteXmlEntry(ZipArchive archive, string entryPath, Action<XmlWriter> writeAction)
    {
        var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using var stream = entry.Open();
        var settings = new XmlWriterSettings
        {
            Encoding = Utf8NoBom,
            OmitXmlDeclaration = false,
            Indent = false,
            CloseOutput = false
        };

        using var writer = XmlWriter.Create(stream, settings);
        writer.WriteStartDocument(standalone: true);
        writeAction(writer);
        writer.WriteEndDocument();
        writer.Flush();
    }

    private static void WriteWorksheetXml(XmlWriter writer, TableData table, double[] colWidths, string fullRangeRef)
    {
        writer.WriteStartElement("worksheet", MainNs);

        // 1. dimension
        writer.WriteStartElement("dimension");
        writer.WriteAttributeString("ref", fullRangeRef);
        writer.WriteEndElement();

        // 2. sheetViews (Freeze top header row)
        writer.WriteStartElement("sheetViews");
        writer.WriteStartElement("sheetView");
        writer.WriteAttributeString("tabSelected", "1");
        writer.WriteAttributeString("workbookViewId", "0");

        writer.WriteStartElement("pane");
        writer.WriteAttributeString("ySplit", "1");
        writer.WriteAttributeString("topLeftCell", "A2");
        writer.WriteAttributeString("activePane", "bottomLeft");
        writer.WriteAttributeString("state", "frozen");
        writer.WriteEndElement();

        writer.WriteStartElement("selection");
        writer.WriteAttributeString("pane", "bottomLeft");
        writer.WriteAttributeString("activeCell", "A2");
        writer.WriteAttributeString("sqref", "A2");
        writer.WriteEndElement();

        writer.WriteEndElement(); // sheetView
        writer.WriteEndElement(); // sheetViews

        // 3. sheetFormatPr
        writer.WriteStartElement("sheetFormatPr");
        writer.WriteAttributeString("defaultRowHeight", "24");
        writer.WriteEndElement();

        // 4. cols (Auto-calculated widths [16..42])
        writer.WriteStartElement("cols");
        for (var c = 0; c < colWidths.Length; c++)
        {
            var idx = (c + 1).ToString(CultureInfo.InvariantCulture);
            writer.WriteStartElement("col");
            writer.WriteAttributeString("min", idx);
            writer.WriteAttributeString("max", idx);
            writer.WriteAttributeString("width", colWidths[c].ToString("0.00", CultureInfo.InvariantCulture));
            writer.WriteAttributeString("customWidth", "1");
            writer.WriteEndElement();
        }
        writer.WriteEndElement();

        // 5. sheetData
        writer.WriteStartElement("sheetData");

        // Header Row (Row 1, style s="1")
        WriteRow(writer, rowIndex: 1, table.Headers, styleIndex: 1, ComputeRowHeight(table.Headers, colWidths, isHeader: true));

        // Data Rows (Rows 2..N, alternating white s="2" / #F8FAFC s="3")
        for (var r = 0; r < table.Rows.Count; r++)
        {
            var rowCells = table.Rows[r];
            var styleIdx = (r % 2 == 1) ? 3 : 2;
            var height = ComputeRowHeight(rowCells, colWidths, isHeader: false);
            WriteRow(writer, rowIndex: r + 2, rowCells, styleIdx, height);
        }

        writer.WriteEndElement(); // sheetData

        // 6. autoFilter
        writer.WriteStartElement("autoFilter");
        writer.WriteAttributeString("ref", fullRangeRef);
        writer.WriteEndElement();

        writer.WriteEndElement(); // worksheet
    }

    private static void WriteRow(XmlWriter writer, int rowIndex, IReadOnlyList<string> cells, int styleIndex, double heightPoints)
    {
        writer.WriteStartElement("row");
        writer.WriteAttributeString("r", rowIndex.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("ht", heightPoints.ToString("0.0", CultureInfo.InvariantCulture));
        writer.WriteAttributeString("customHeight", "1");

        var styleStr = styleIndex.ToString(CultureInfo.InvariantCulture);
        for (var c = 0; c < cells.Count; c++)
        {
            var cellRef = $"{ToExcelColumnName(c + 1)}{rowIndex}";
            var value = SanitizeXmlText(NormalizeNewLines(cells[c]));

            writer.WriteStartElement("c");
            writer.WriteAttributeString("r", cellRef);
            writer.WriteAttributeString("s", styleStr);
            writer.WriteAttributeString("t", "inlineStr");

            writer.WriteStartElement("is");
            writer.WriteStartElement("t");
            writer.WriteAttributeString("xml", "space", null, "preserve");
            WriteMultilineXmlText(writer, value);
            writer.WriteEndElement(); // t
            writer.WriteEndElement(); // is

            writer.WriteEndElement(); // c
        }

        writer.WriteEndElement(); // row
    }

    private static void WriteMultilineXmlText(XmlWriter writer, string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                writer.WriteRaw("&#10;");
            if (lines[i].Length > 0)
                writer.WriteString(lines[i]);
        }
    }

    private static void WriteStylesXml(XmlWriter writer)
    {
        writer.WriteStartElement("styleSheet", MainNs);

        // Fonts
        writer.WriteStartElement("fonts");
        writer.WriteAttributeString("count", "2");

        // Font 0: Body (Calibri 11pt #0F172A)
        writer.WriteStartElement("font");
        WriteValElement(writer, "sz", "11");
        WriteColorRgb(writer, "FF0F172A");
        WriteValElement(writer, "name", "Calibri");
        WriteValElement(writer, "family", "2");
        writer.WriteEndElement();

        // Font 1: Header (Calibri 11pt Bold White)
        writer.WriteStartElement("font");
        writer.WriteStartElement("b"); writer.WriteEndElement();
        WriteValElement(writer, "sz", "11");
        WriteColorRgb(writer, "FFFFFFFF");
        WriteValElement(writer, "name", "Calibri");
        WriteValElement(writer, "family", "2");
        writer.WriteEndElement();

        writer.WriteEndElement(); // fonts

        // Fills (0=none, 1=gray125 reserved by OpenXML, 2=#1E3A8A, 3=#F8FAFC)
        writer.WriteStartElement("fills");
        writer.WriteAttributeString("count", "4");

        WritePatternFill(writer, "none", null);
        WritePatternFill(writer, "gray125", null);
        WritePatternFill(writer, "solid", "FF1E3A8A");
        WritePatternFill(writer, "solid", "FFF8FAFC");

        writer.WriteEndElement(); // fills

        // Borders
        writer.WriteStartElement("borders");
        writer.WriteAttributeString("count", "2");

        writer.WriteStartElement("border");
        writer.WriteStartElement("left"); writer.WriteEndElement();
        writer.WriteStartElement("right"); writer.WriteEndElement();
        writer.WriteStartElement("top"); writer.WriteEndElement();
        writer.WriteStartElement("bottom"); writer.WriteEndElement();
        writer.WriteStartElement("diagonal"); writer.WriteEndElement();
        writer.WriteEndElement();

        writer.WriteStartElement("border");
        WriteThinBorderEdge(writer, "left", "FFCBD5E1");
        WriteThinBorderEdge(writer, "right", "FFCBD5E1");
        WriteThinBorderEdge(writer, "top", "FFCBD5E1");
        WriteThinBorderEdge(writer, "bottom", "FFCBD5E1");
        writer.WriteStartElement("diagonal"); writer.WriteEndElement();
        writer.WriteEndElement();

        writer.WriteEndElement(); // borders

        // cellStyleXfs
        writer.WriteStartElement("cellStyleXfs");
        writer.WriteAttributeString("count", "1");
        writer.WriteStartElement("xf");
        writer.WriteAttributeString("numFmtId", "0");
        writer.WriteAttributeString("fontId", "0");
        writer.WriteAttributeString("fillId", "0");
        writer.WriteAttributeString("borderId", "0");
        writer.WriteEndElement();
        writer.WriteEndElement();

        // cellXfs
        writer.WriteStartElement("cellXfs");
        writer.WriteAttributeString("count", "4");

        // 0: Default
        WriteCellXf(writer, 0, 0, 0, applyFont: false, applyFill: false, applyBorder: false, horizontal: null);
        // 1: Header (#1E3A8A, bold white, centered, wrapText)
        WriteCellXf(writer, 1, 2, 1, applyFont: true, applyFill: true, applyBorder: true, horizontal: "center");
        // 2: Even Data Row (white, thin border, wrapText)
        WriteCellXf(writer, 0, 0, 1, applyFont: true, applyFill: false, applyBorder: true, horizontal: "left");
        // 3: Odd Data Row (#F8FAFC zebra, thin border, wrapText)
        WriteCellXf(writer, 0, 3, 1, applyFont: true, applyFill: true, applyBorder: true, horizontal: "left");

        writer.WriteEndElement(); // cellXfs

        // cellStyles
        writer.WriteStartElement("cellStyles");
        writer.WriteAttributeString("count", "1");
        writer.WriteStartElement("cellStyle");
        writer.WriteAttributeString("name", "Normal");
        writer.WriteAttributeString("xfId", "0");
        writer.WriteAttributeString("builtinId", "0");
        writer.WriteEndElement();
        writer.WriteEndElement();

        writer.WriteEndElement(); // styleSheet
    }

    private static void WriteContentTypesXml(XmlWriter writer)
    {
        writer.WriteStartElement("Types", ContentTypesNs);
        WriteContentDefault(writer, "rels", "application/vnd.openxmlformats-package.relationships+xml");
        WriteContentDefault(writer, "xml", "application/xml");
        WriteContentOverride(writer, "/xl/workbook.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml");
        WriteContentOverride(writer, "/xl/worksheets/sheet1.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml");
        WriteContentOverride(writer, "/xl/styles.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml");
        writer.WriteEndElement();
    }

    private static void WriteRootRelsXml(XmlWriter writer)
    {
        writer.WriteStartElement("Relationships", PkgRelNs);
        writer.WriteStartElement("Relationship");
        writer.WriteAttributeString("Id", "rId1");
        writer.WriteAttributeString("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument");
        writer.WriteAttributeString("Target", "xl/workbook.xml");
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteWorkbookXml(XmlWriter writer, string sheetName)
    {
        writer.WriteStartElement("workbook", MainNs);
        writer.WriteAttributeString("xmlns", "r", null, RelNs);
        writer.WriteStartElement("sheets");
        writer.WriteStartElement("sheet");
        writer.WriteAttributeString("name", sheetName);
        writer.WriteAttributeString("sheetId", "1");
        writer.WriteAttributeString("id", RelNs, "rId1");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteWorkbookRelsXml(XmlWriter writer)
    {
        writer.WriteStartElement("Relationships", PkgRelNs);
        WriteRel(writer, "rId1", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet", "worksheets/sheet1.xml");
        WriteRel(writer, "rId2", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles", "styles.xml");
        writer.WriteEndElement();
    }

    private static void WriteContentDefault(XmlWriter w, string ext, string type)
    {
        w.WriteStartElement("Default");
        w.WriteAttributeString("Extension", ext);
        w.WriteAttributeString("ContentType", type);
        w.WriteEndElement();
    }

    private static void WriteContentOverride(XmlWriter w, string partName, string type)
    {
        w.WriteStartElement("Override");
        w.WriteAttributeString("PartName", partName);
        w.WriteAttributeString("ContentType", type);
        w.WriteEndElement();
    }

    private static void WriteRel(XmlWriter w, string id, string type, string target)
    {
        w.WriteStartElement("Relationship");
        w.WriteAttributeString("Id", id);
        w.WriteAttributeString("Type", type);
        w.WriteAttributeString("Target", target);
        w.WriteEndElement();
    }

    private static void WriteValElement(XmlWriter w, string name, string val)
    {
        w.WriteStartElement(name);
        w.WriteAttributeString("val", val);
        w.WriteEndElement();
    }

    private static void WriteColorRgb(XmlWriter w, string argb)
    {
        w.WriteStartElement("color");
        w.WriteAttributeString("rgb", argb);
        w.WriteEndElement();
    }

    private static void WritePatternFill(XmlWriter w, string patternType, string? fgArgb)
    {
        w.WriteStartElement("fill");
        w.WriteStartElement("patternFill");
        w.WriteAttributeString("patternType", patternType);
        if (!string.IsNullOrEmpty(fgArgb))
        {
            w.WriteStartElement("fgColor");
            w.WriteAttributeString("rgb", fgArgb);
            w.WriteEndElement();
            w.WriteStartElement("bgColor");
            w.WriteAttributeString("indexed", "64");
            w.WriteEndElement();
        }
        w.WriteEndElement();
        w.WriteEndElement();
    }

    private static void WriteThinBorderEdge(XmlWriter w, string side, string argb)
    {
        w.WriteStartElement(side);
        w.WriteAttributeString("style", "thin");
        WriteColorRgb(w, argb);
        w.WriteEndElement();
    }

    private static void WriteCellXf(XmlWriter w, int fontId, int fillId, int borderId, bool applyFont, bool applyFill, bool applyBorder, string? horizontal)
    {
        w.WriteStartElement("xf");
        w.WriteAttributeString("numFmtId", "0");
        w.WriteAttributeString("fontId", fontId.ToString(CultureInfo.InvariantCulture));
        w.WriteAttributeString("fillId", fillId.ToString(CultureInfo.InvariantCulture));
        w.WriteAttributeString("borderId", borderId.ToString(CultureInfo.InvariantCulture));
        w.WriteAttributeString("xfId", "0");
        if (applyFont) w.WriteAttributeString("applyFont", "1");
        if (applyFill) w.WriteAttributeString("applyFill", "1");
        if (applyBorder) w.WriteAttributeString("applyBorder", "1");
        if (!string.IsNullOrEmpty(horizontal))
        {
            w.WriteAttributeString("applyAlignment", "1");
            w.WriteStartElement("alignment");
            w.WriteAttributeString("horizontal", horizontal);
            w.WriteAttributeString("vertical", "center");
            w.WriteAttributeString("wrapText", "1");
            w.WriteEndElement();
        }
        w.WriteEndElement();
    }

    private static double[] ComputeColumnWidths(TableData table, int colCount)
    {
        var widths = new double[colCount];
        for (var c = 0; c < colCount; c++)
        {
            var maxLineLen = 0;
            if (c < table.Headers.Count)
                maxLineLen = Math.Max(maxLineLen, GetLongestLineLength(table.Headers[c]));

            foreach (var row in table.Rows)
            {
                if (c < row.Count)
                    maxLineLen = Math.Max(maxLineLen, GetLongestLineLength(row[c]));
            }

            widths[c] = Math.Clamp(maxLineLen + 4.0, MinColumnWidth, MaxColumnWidth);
        }
        return widths;
    }

    private static double ComputeRowHeight(IReadOnlyList<string> cells, double[] colWidths, bool isHeader)
    {
        var maxVisualLines = 1;
        for (var c = 0; c < cells.Count && c < colWidths.Length; c++)
        {
            var text = NormalizeNewLines(cells[c]);
            if (string.IsNullOrEmpty(text)) continue;

            var usableWidth = Math.Max(10.0, colWidths[c] - 2.5);
            var visualLines = 0;
            foreach (var segment in text.Split('\n'))
                visualLines += Math.Max(1, (int)Math.Ceiling(segment.Length / usableWidth));

            if (visualLines > maxVisualLines)
                maxVisualLines = visualLines;
        }

        var height = maxVisualLines * LineHeightPoints + RowVerticalPaddingPoints;
        return isHeader ? Math.Max(32.0, height) : Math.Max(28.0, height);
    }

    private static int GetLongestLineLength(string? value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        var max = 0;
        foreach (var line in NormalizeNewLines(value).Split('\n'))
            if (line.Length > max) max = line.Length;
        return max;
    }

    public static string ToExcelColumnName(int columnNumberOneBased)
    {
        var dividend = columnNumberOneBased;
        var sb = new StringBuilder();
        while (dividend > 0)
        {
            var modulo = (dividend - 1) % 26;
            sb.Insert(0, (char)('A' + modulo));
            dividend = (dividend - modulo) / 26;
        }
        return sb.ToString();
    }

    private static string NormalizeNewLines(string? value) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Replace("\r\n", "\n").Replace('\r', '\n');

    private static string SanitizeXmlText(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch == '\t' || ch == '\n' || ch == '\r' || (ch >= 0x20 && ch <= 0xD7FF) || (ch >= 0xE000 && ch <= 0xFFFD))
                sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string SanitizeSheetName(string name)
    {
        var invalid = new[] { '\\', '/', '*', '[', ']', ':', '?' };
        var cleaned = new string(name.Where(c => !invalid.Contains(c)).ToArray()).Trim();
        if (string.IsNullOrEmpty(cleaned)) cleaned = "Analiz Tablosu";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }
}
