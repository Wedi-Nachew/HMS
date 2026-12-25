using System.Data;
using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace HMS.Services;

/// <summary>
/// Exports tabular reports to CSV, Excel (.xlsx OpenXML) and PDF (.pdf 1.4)
/// without external third-party dependencies.
/// </summary>
public static class ReportExporter
{
    public static void ExportToCsv(DataTable table, string filePath)
    {
        ValidateExportInput(table, filePath);

        StringBuilder csv = new();

        csv.AppendLine(string.Join(
            ",",
            table.Columns.Cast<DataColumn>().Select(column => EscapeCsv(column.ColumnName))
        ));

        foreach (DataRow row in table.Rows)
        {
            IEnumerable<string> values = table.Columns
                .Cast<DataColumn>()
                .Select(column =>
                {
                    string value = row.IsNull(column)
                        ? string.Empty
                        : FormatCellValue(row[column], column.DataType);
                    return EscapeCsv(value);
                });

            csv.AppendLine(string.Join(",", values));
        }

        File.WriteAllText(filePath, csv.ToString(), new UTF8Encoding(true));
    }

    public static void ExportToExcel(
        DataTable table,
        string reportTitle,
        DateTime startDate,
        DateTime endDate,
        string filePath)
    {
        ValidateExportInput(table, filePath);

        using FileStream stream = new(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using ZipArchive archive = new(stream, ZipArchiveMode.Create, leaveOpen: false);

        WriteZipEntry(archive, "[Content_Types].xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="xml" ContentType="application/xml"/>
              <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
              <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
              <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
            </Types>
            """);

        WriteZipEntry(archive, "_rels/.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """);

        WriteZipEntry(archive, "xl/workbook.xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                      xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <sheets>
                <sheet name="Report" sheetId="1" r:id="rId1"/>
              </sheets>
            </workbook>
            """);

        WriteZipEntry(archive, "xl/_rels/workbook.xml.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
            </Relationships>
            """);

        WriteZipEntry(archive, "xl/styles.xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <numFmts count="2">
                <numFmt numFmtId="164" formatCode="#,##0.00"/>
                <numFmt numFmtId="165" formatCode="#,##0"/>
              </numFmts>
              <fonts count="3">
                <font><sz val="10"/><name val="Calibri"/></font>
                <font><b/><sz val="10"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font>
                <font><b/><sz val="13"/><color rgb="FF162741"/><name val="Calibri"/></font>
              </fonts>
              <fills count="3">
                <fill><patternFill patternType="none"/></fill>
                <fill><patternFill patternType="gray125"/></fill>
                <fill><patternFill patternType="solid"><fgColor rgb="FF162741"/></patternFill></fill>
              </fills>
              <borders count="2">
                <border><left/><right/><top/><bottom/><diagonal/></border>
                <border>
                  <left style="thin"><color rgb="FFD1D5DB"/></left>
                  <right style="thin"><color rgb="FFD1D5DB"/></right>
                  <top style="thin"><color rgb="FFD1D5DB"/></top>
                  <bottom style="thin"><color rgb="FFD1D5DB"/></bottom>
                </border>
              </borders>
              <cellStyleXfs count="1">
                <xf numFmtId="0" fontId="0" fillId="0" borderId="0"/>
              </cellStyleXfs>
              <cellXfs count="5">
                <xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1"/>
                <xf numFmtId="0" fontId="1" fillId="2" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1"/>
                <xf numFmtId="164" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1"/>
                <xf numFmtId="165" fontId="0" fillId="0" borderId="1" xfId="0" applyNumberFormat="1" applyBorder="1"/>
                <xf numFmtId="0" fontId="2" fillId="0" borderId="0" xfId="0" applyFont="1"/>
              </cellXfs>
            </styleSheet>
            """);

        WriteZipEntry(archive, "xl/worksheets/sheet1.xml", BuildWorksheetXml(table, reportTitle, startDate, endDate));
    }

    private static string BuildWorksheetXml(
        DataTable table,
        string reportTitle,
        DateTime startDate,
        DateTime endDate)
    {
        int colCount = table.Columns.Count;
        int[] maxWidths = new int[colCount];
        for (int c = 0; c < colCount; c++)
        {
            maxWidths[c] = Math.Max(12, table.Columns[c].ColumnName.Length + 4);
        }

        foreach (DataRow row in table.Rows)
        {
            for (int c = 0; c < colCount; c++)
            {
                if (!row.IsNull(c))
                {
                    int len = FormatCellValue(row[c], table.Columns[c].DataType).Length + 3;
                    if (len > maxWidths[c])
                    {
                        maxWidths[c] = Math.Min(48, len);
                    }
                }
            }
        }

        StringBuilder sb = new();
        sb.Append("""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <cols>
            """);

        for (int c = 0; c < colCount; c++)
        {
            sb.Append($"""<col min="{c + 1}" max="{c + 1}" width="{maxWidths[c]}" customWidth="1"/>""");
        }

        sb.Append("</cols><sheetData>");

        // Row 1: Title
        sb.Append($"""<row r="1"><c r="A1" t="inlineStr" s="4"><is><t>{EscapeXml($"MEDCARE HMS - {reportTitle}")}</t></is></c></row>""");
        // Row 2: Subtitle
        string periodText = $"Period: {startDate:dd MMM yyyy} to {endDate:dd MMM yyyy} | Generated: {DateTime.Now:dd MMM yyyy HH:mm}";
        sb.Append($"""<row r="2"><c r="A2" t="inlineStr"><is><t>{EscapeXml(periodText)}</t></is></c></row>""");

        // Row 4: Table headers
        int rowIndex = 4;
        sb.Append($"""<row r="{rowIndex}">""");
        for (int c = 0; c < colCount; c++)
        {
            string cellRef = $"{ColumnLetters(c)}{rowIndex}";
            sb.Append($"""<c r="{cellRef}" t="inlineStr" s="1"><is><t>{EscapeXml(table.Columns[c].ColumnName)}</t></is></c>""");
        }
        sb.Append("</row>");

        // Data rows
        foreach (DataRow row in table.Rows)
        {
            rowIndex++;
            sb.Append($"""<row r="{rowIndex}">""");
            for (int c = 0; c < colCount; c++)
            {
                string cellRef = $"{ColumnLetters(c)}{rowIndex}";
                if (row.IsNull(c))
                {
                    sb.Append($"""<c r="{cellRef}" t="inlineStr" s="0"><is><t></t></is></c>""");
                    continue;
                }

                Type colType = table.Columns[c].DataType;
                if (colType == typeof(decimal) || colType == typeof(double))
                {
                    string num = Convert.ToDecimal(row[c], CultureInfo.InvariantCulture)
                        .ToString("0.00", CultureInfo.InvariantCulture);
                    sb.Append($"""<c r="{cellRef}" s="2"><v>{num}</v></c>""");
                }
                else if (colType == typeof(long) || colType == typeof(int))
                {
                    string num = Convert.ToInt64(row[c], CultureInfo.InvariantCulture)
                        .ToString(CultureInfo.InvariantCulture);
                    sb.Append($"""<c r="{cellRef}" s="3"><v>{num}</v></c>""");
                }
                else
                {
                    string text = Convert.ToString(row[c], CultureInfo.InvariantCulture) ?? string.Empty;
                    sb.Append($"""<c r="{cellRef}" t="inlineStr" s="0"><is><t>{EscapeXml(text)}</t></is></c>""");
                }
            }
            sb.Append("</row>");
        }

        sb.Append("</sheetData></worksheet>");
        return sb.ToString();
    }

    public static void ExportToPdf(
        DataTable table,
        string reportTitle,
        DateTime startDate,
        DateTime endDate,
        string filePath)
    {
        ValidateExportInput(table, filePath);

        // Landscape A4: 842 x 595 points
        const double pageWidth = 842.0;
        const double pageHeight = 595.0;
        const double margin = 36.0;
        const double contentWidth = pageWidth - (margin * 2);
        const double rowHeight = 18.0;
        const double headerRowHeight = 22.0;

        int colCount = table.Columns.Count;
        double[] colWidths = ComputePdfColumnWidths(table, contentWidth);

        // Paginate rows
        const double firstPageTopY = pageHeight - 108.0;
        const double nextPageTopY = pageHeight - 70.0;
        const double bottomLimit = margin + 26.0;

        int firstPageRows = Math.Max(1, (int)Math.Floor((firstPageTopY - headerRowHeight - bottomLimit) / rowHeight));
        int nextPageRows = Math.Max(1, (int)Math.Floor((nextPageTopY - headerRowHeight - bottomLimit) / rowHeight));

        List<List<DataRow>> pages = [];
        if (table.Rows.Count == 0)
        {
            pages.Add([]);
        }
        else
        {
            int idx = 0;
            while (idx < table.Rows.Count)
            {
                int take = pages.Count == 0 ? firstPageRows : nextPageRows;
                List<DataRow> slice = [];
                for (int i = 0; i < take && idx < table.Rows.Count; i++, idx++)
                {
                    slice.Add(table.Rows[idx]);
                }
                pages.Add(slice);
            }
        }

        List<string> pageStreams = [];
        for (int p = 0; p < pages.Count; p++)
        {
            pageStreams.Add(BuildPdfPageStream(
                table,
                pages[p],
                colWidths,
                reportTitle,
                startDate,
                endDate,
                p + 1,
                pages.Count,
                pageWidth,
                pageHeight,
                margin,
                contentWidth,
                rowHeight,
                headerRowHeight
            ));
        }

        byte[] pdfBytes = AssemblePdfDocument(pageStreams, pageWidth, pageHeight);
        File.WriteAllBytes(filePath, pdfBytes);
    }

    private static double[] ComputePdfColumnWidths(DataTable table, double totalWidth)
    {
        int colCount = table.Columns.Count;
        double[] weights = new double[colCount];
        double sum = 0;

        for (int c = 0; c < colCount; c++)
        {
            int maxLen = Math.Max(8, table.Columns[c].ColumnName.Length);
            int sampleRows = Math.Min(table.Rows.Count, 50);
            for (int r = 0; r < sampleRows; r++)
            {
                if (!table.Rows[r].IsNull(c))
                {
                    int len = FormatCellValue(table.Rows[r][c], table.Columns[c].DataType).Length;
                    maxLen = Math.Max(maxLen, Math.Min(36, len));
                }
            }
            weights[c] = maxLen;
            sum += maxLen;
        }

        double[] widths = new double[colCount];
        for (int c = 0; c < colCount; c++)
        {
            widths[c] = totalWidth * (weights[c] / sum);
        }
        return widths;
    }

    private static string BuildPdfPageStream(
        DataTable table,
        List<DataRow> rows,
        double[] colWidths,
        string reportTitle,
        DateTime startDate,
        DateTime endDate,
        int pageNum,
        int totalPages,
        double pageWidth,
        double pageHeight,
        double margin,
        double contentWidth,
        double rowHeight,
        double headerRowHeight)
    {
        StringBuilder s = new();

        if (pageNum == 1)
        {
            // Title
            s.AppendLine("0.086 0.153 0.255 rg");
            s.AppendLine($"BT /F2 15 Tf {F(margin)} {F(pageHeight - 44)} Td ({EscapePdf($"MEDCARE HMS - {reportTitle}")}) Tj ET");

            s.AppendLine("0.42 0.45 0.50 rg");
            string meta = $"Period: {startDate:dd MMM yyyy} - {endDate:dd MMM yyyy}   |   Generated: {DateTime.Now:dd MMM yyyy HH:mm}   |   Records: {table.Rows.Count}";
            s.AppendLine($"BT /F1 9 Tf {F(margin)} {F(pageHeight - 62)} Td ({EscapePdf(meta)}) Tj ET");

            s.AppendLine("0.85 0.87 0.90 RG 0.7 w");
            s.AppendLine($"{F(margin)} {F(pageHeight - 74)} m {F(pageWidth - margin)} {F(pageHeight - 74)} l S");
        }
        else
        {
            s.AppendLine("0.42 0.45 0.50 rg");
            s.AppendLine($"BT /F2 10 Tf {F(margin)} {F(pageHeight - 40)} Td ({EscapePdf($"MEDCARE HMS - {reportTitle} (continued)")}) Tj ET");
        }

        double y = pageNum == 1 ? pageHeight - 108.0 : pageHeight - 70.0;

        // Table header bar
        s.AppendLine("0.086 0.153 0.255 rg");
        s.AppendLine($"{F(margin)} {F(y)} {F(contentWidth)} {F(headerRowHeight)} re f");

        s.AppendLine("1 1 1 rg");
        double x = margin;
        for (int c = 0; c < table.Columns.Count; c++)
        {
            string title = TruncateForWidth(table.Columns[c].ColumnName, colWidths[c], 8.0);
            s.AppendLine($"BT /F2 8 Tf {F(x + 4)} {F(y + 7)} Td ({EscapePdf(title)}) Tj ET");
            x += colWidths[c];
        }

        // Data rows
        for (int r = 0; r < rows.Count; r++)
        {
            y -= rowHeight;

            if (r % 2 == 1)
            {
                s.AppendLine("0.96 0.97 0.99 rg");
                s.AppendLine($"{F(margin)} {F(y)} {F(contentWidth)} {F(rowHeight)} re f");
            }

            s.AppendLine("0.88 0.90 0.93 RG 0.4 w");
            s.AppendLine($"{F(margin)} {F(y)} m {F(margin + contentWidth)} {F(y)} l S");

            s.AppendLine("0.12 0.16 0.22 rg");
            x = margin;
            for (int c = 0; c < table.Columns.Count; c++)
            {
                DataColumn col = table.Columns[c];
                string raw = rows[r].IsNull(c)
                    ? string.Empty
                    : FormatCellValue(rows[r][c], col.DataType);

                string text = TruncateForWidth(raw, colWidths[c], 7.5);
                bool numeric = col.DataType == typeof(decimal) ||
                               col.DataType == typeof(double) ||
                               col.DataType == typeof(long) ||
                               col.DataType == typeof(int);

                double tx = x + 4;
                if (numeric)
                {
                    double estTextWidth = text.Length * 4.2;
                    tx = Math.Max(x + 4, x + colWidths[c] - estTextWidth - 5);
                }

                s.AppendLine($"BT /F1 7.5 Tf {F(tx)} {F(y + 5)} Td ({EscapePdf(text)}) Tj ET");
                x += colWidths[c];
            }
        }

        if (rows.Count == 0)
        {
            y -= rowHeight;
            s.AppendLine("0.42 0.45 0.50 rg");
            s.AppendLine($"BT /F1 9 Tf {F(margin + 4)} {F(y + 4)} Td (No records found for the selected period.) Tj ET");
        }

        // Footer
        s.AppendLine("0.42 0.45 0.50 rg");
        s.AppendLine($"BT /F1 8 Tf {F(pageWidth - margin - 65)} {F(20)} Td (Page {pageNum} of {totalPages}) Tj ET");

        return s.ToString();
    }

    private static byte[] AssemblePdfDocument(
        List<string> pageStreams,
        double pageWidth,
        double pageHeight)
    {
        // Object layout:
        // 1: Catalog
        // 2: Pages
        // 3: Font F1 (Helvetica)
        // 4: Font F2 (Helvetica-Bold)
        // 5..(5 + 2*N - 1): Page obj, Content obj pairs
        List<byte[]> objects = [];
        int pageCount = pageStreams.Count;

        List<int> pageIds = [];
        for (int i = 0; i < pageCount; i++)
        {
            pageIds.Add(5 + (i * 2));
        }

        objects.Add(Encoding.ASCII.GetBytes("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"));
        objects.Add(Encoding.ASCII.GetBytes(
            $"2 0 obj\n<< /Type /Pages /Kids [{string.Join(" ", pageIds.Select(id => $"{id} 0 R"))}] /Count {pageCount} >>\nendobj\n"
        ));
        objects.Add(Encoding.ASCII.GetBytes(
            "3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n"
        ));
        objects.Add(Encoding.ASCII.GetBytes(
            "4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n"
        ));

        for (int i = 0; i < pageCount; i++)
        {
            int pageObjId = 5 + (i * 2);
            int contentObjId = pageObjId + 1;
            byte[] streamBytes = Encoding.Latin1.GetBytes(pageStreams[i]);

            objects.Add(Encoding.ASCII.GetBytes(
                $"{pageObjId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(pageWidth)} {F(pageHeight)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObjId} 0 R >>\nendobj\n"
            ));

            byte[] contentHeader = Encoding.ASCII.GetBytes(
                $"{contentObjId} 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n"
            );
            byte[] contentFooter = Encoding.ASCII.GetBytes("\nendstream\nendobj\n");

            byte[] combined = new byte[contentHeader.Length + streamBytes.Length + contentFooter.Length];
            Buffer.BlockCopy(contentHeader, 0, combined, 0, contentHeader.Length);
            Buffer.BlockCopy(streamBytes, 0, combined, contentHeader.Length, streamBytes.Length);
            Buffer.BlockCopy(contentFooter, 0, combined, contentHeader.Length + streamBytes.Length, contentFooter.Length);
            objects.Add(combined);
        }

        using MemoryStream ms = new();
        byte[] header = Encoding.ASCII.GetBytes("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
        ms.Write(header, 0, header.Length);

        List<long> offsets = [0];
        foreach (byte[] obj in objects)
        {
            offsets.Add(ms.Position);
            ms.Write(obj, 0, obj.Length);
        }

        long xrefPos = ms.Position;
        StringBuilder xref = new();
        xref.AppendLine("xref");
        xref.AppendLine($"0 {objects.Count + 1}");
        xref.AppendLine("0000000000 65535 f ");
        for (int i = 1; i < offsets.Count; i++)
        {
            xref.AppendLine($"{offsets[i]:D10} 00000 n ");
        }
        xref.AppendLine("trailer");
        xref.AppendLine($"<< /Size {objects.Count + 1} /Root 1 0 R >>");
        xref.AppendLine("startxref");
        xref.AppendLine(xrefPos.ToString(CultureInfo.InvariantCulture));
        xref.Append("%%EOF");

        byte[] xrefBytes = Encoding.ASCII.GetBytes(xref.ToString());
        ms.Write(xrefBytes, 0, xrefBytes.Length);
        return ms.ToArray();
    }

    private static string FormatCellValue(object value, Type dataType)
    {
        if (dataType == typeof(decimal))
        {
            return Convert.ToDecimal(value, CultureInfo.InvariantCulture)
                .ToString("N2", CultureInfo.InvariantCulture);
        }

        if (dataType == typeof(double))
        {
            return Convert.ToDouble(value, CultureInfo.InvariantCulture)
                .ToString("0.##", CultureInfo.InvariantCulture);
        }

        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string TruncateForWidth(string text, double columnWidth, double fontSize)
    {
        double usable = Math.Max(12, columnWidth - 8);
        int maxChars = Math.Max(3, (int)Math.Floor(usable / (fontSize * 0.52)));
        return text.Length <= maxChars ? text : text[..(maxChars - 2)] + "..";
    }

    private static string F(double val) => val.ToString("0.##", CultureInfo.InvariantCulture);

    private static string EscapePdf(string text)
    {
        StringBuilder sb = new(text.Length);
        foreach (char ch in text)
        {
            switch (ch)
            {
                case '\\': sb.Append("\\\\"); break;
                case '(': sb.Append("\\("); break;
                case ')': sb.Append("\\)"); break;
                case '\r':
                case '\n': sb.Append(' '); break;
                default:
                    sb.Append(ch <= 255 ? ch : '?');
                    break;
            }
        }
        return sb.ToString();
    }

    private static void WriteZipEntry(ZipArchive archive, string entryName, string content)
    {
        ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using StreamWriter writer = new(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    private static string ColumnLetters(int zeroBasedIndex)
    {
        int n = zeroBasedIndex + 1;
        StringBuilder sb = new();
        while (n > 0)
        {
            int rem = (n - 1) % 26;
            sb.Insert(0, (char)('A' + rem));
            n = (n - 1) / 26;
        }
        return sb.ToString();
    }

    private static string EscapeXml(string value)
    {
        return SecurityElement.Escape(value) ?? string.Empty;
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') ||
            value.Contains('"') ||
            value.Contains('\n') ||
            value.Contains('\r'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }

    private static void ValidateExportInput(DataTable table, string filePath)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (table.Columns.Count == 0)
        {
            throw new InvalidOperationException("There is no report data to export.");
        }
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("Export file path is required.", nameof(filePath));
        }
    }
}
