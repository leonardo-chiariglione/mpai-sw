using System.Runtime.CompilerServices;

namespace Mpai.Aif.Tests;

// THE TESTS NEVER WRITE INTO THE PERSON'S RECORD OF ORDERS (N-82, 2026-12-08): a test that runs an A-User did (27 rows of "Host" in it, 2026-12-07).
internal static class OrderRecordElsewhere
{
    [ModuleInitializer]
    internal static void Set()
    {
        var folder = Path.Combine(Path.GetTempPath(), "mmm-order-record-of-tests");
        Mpai.Mmm.Server.OrderRecord.Entries = Path.Combine(folder, "entries.tsv");
        Mpai.Mmm.Server.OrderRecord.Workbook = Path.Combine(folder, "record.xlsx");
    }
}
