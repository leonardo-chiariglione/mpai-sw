using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Mpai.Mmm.Server;

// THE RECORD OF ORDERS AND RESPONSES (2026-12-07): an Excel file in Downloads that its reader opens at any time, one row for each - time, ORDER or RESPONSE, from, "to" whom, the words.
// The entries are kept in a tab-separated file, and the Excel file is written anew from it: while it is open in Excel it cannot be written, and the next entry brings it up to date.
public static class OrderRecord
{
    // (set elsewhere by the tests, which must not write into the person's record)
    public static string Workbook { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "MMM-orders-and-responses.xlsx");
    public static string Entries { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MMM", "orders-and-responses.tsv");
    private static readonly object writing = new();

    public static void Add(bool order, string from, string to, string words, string? entries = null, string? workbook = null)
    {
        entries ??= Entries; workbook ??= Workbook;
        static string Cell(string s) => s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        lock (writing)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(entries)!);
            File.AppendAllText(entries, string.Join('\t', DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), order ? "ORDER" : "RESPONSE", Cell(from), Cell(to), Cell(words)) + "\n");
            try { Write(File.ReadAllLines(entries).Select(l => l.Split('\t')), workbook); }
            catch (IOException) { }                              // open in Excel: written at the next entry
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Write(IEnumerable<string[]> rows, string path)
    {
        // the layout of the reader's own example (2026-12-07): no headings; the time as an Excel date and time; the fourth cell "to <name>"
        var sheet = new StringBuilder("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
            + "<cols><col min=\"1\" max=\"1\" width=\"17.7\" customWidth=\"1\"/><col min=\"2\" max=\"2\" width=\"12.3\" customWidth=\"1\"/><col min=\"3\" max=\"3\" width=\"19.9\" customWidth=\"1\"/><col min=\"4\" max=\"4\" width=\"22.3\" customWidth=\"1\"/><col min=\"5\" max=\"5\" width=\"90\" customWidth=\"1\"/></cols><sheetData>");
        static string Words(string value) => "<c t=\"inlineStr\"><is><t>" + SecurityElement.Escape(new string(value.Where(c => !char.IsControl(c)).ToArray())) + "</t></is></c>";
        foreach (var row in rows.Where(r => r.Length == 5))
        {
            var time = DateTime.ParseExact(row[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture).ToOADate();
            sheet.Append("<row><c s=\"1\"><v>").Append(time.ToString(CultureInfo.InvariantCulture)).Append("</v></c>").Append(Words(row[1])).Append(Words(row[2])).Append(Words("to " + row[3])).Append(Words(row[4])).Append("</row>");
        }
        sheet.Append("</sheetData></worksheet>");
        var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Part(string name, string xml) { using var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false)); w.Write(xml); }
            const string package = "http://schemas.openxmlformats.org/package/2006/", office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", type = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
            Part("[Content_Types].xml", $"<Types xmlns=\"{package}content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                + $"<Override PartName=\"/xl/workbook.xml\" ContentType=\"{type}sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"{type}worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"{type}styles+xml\"/></Types>");
            Part("_rels/.rels", $"<Relationships xmlns=\"{package}relationships\"><Relationship Id=\"rId1\" Type=\"{office}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Part("xl/workbook.xml", $"<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"{office}\"><sheets><sheet name=\"Orders and responses\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Part("xl/_rels/workbook.xml.rels", $"<Relationships xmlns=\"{package}relationships\"><Relationship Id=\"rId1\" Type=\"{office}/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"{office}/styles\" Target=\"styles.xml\"/></Relationships>");
            // style 1: date and time (Excel's format 22)
            Part("xl/styles.xml", "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders>"
                + "<cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"2\"><xf/><xf numFmtId=\"22\" applyNumberFormat=\"1\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
            Part("xl/worksheets/sheet1.xml", sheet.ToString());
        }
        File.WriteAllBytes(path, buffer.ToArray());
    }
}
