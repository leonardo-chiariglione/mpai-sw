using System.IO;
using System.IO.Compression;
using Mpai.Mmm.Server;
using Xunit;

namespace Mpai.Aif.Tests;

public class OrderRecordTests
{
    [Fact]
    public void EachOrderAndResponseIsARowOfTheExcelFile()
    {
        var folder = Path.Combine(Path.GetTempPath(), "mmm-order-record-test");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        var entries = Path.Combine(folder, "entries.tsv"); var workbook = Path.Combine(folder, "record.xlsx");
        OrderRecord.Add(true, "Leonardo", "Anna", "tell me who <it> is & wait", entries, workbook);
        OrderRecord.Add(false, "Anna", "Leonardo", "Leo is at the door.", entries, workbook);
        using var zip = ZipFile.OpenRead(workbook);
        using var sheet = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = sheet.ReadToEnd();
        Assert.Equal(2, xml.Split("<row>").Length - 1);
        Assert.Contains("to Anna", xml);
        Assert.Contains("tell me who &lt;it&gt; is &amp; wait", xml);
    }
}
