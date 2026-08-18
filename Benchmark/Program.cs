using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using TextAnalysisTool.NET;

class Program
{
    static void Main(string[] args)
    {
        string filePath = args.Length > 0 ? args[0] : @"e:\迅雷下载\TextAnalysisTool.NET\test_180mb.txt";
        Console.WriteLine($"Loading: {filePath}");

        var sw = Stopwatch.StartNew();

        // Step 1: Read bytes
        byte[] data = File.ReadAllBytes(filePath);
        Console.WriteLine($"1. File.ReadAllBytes: {sw.ElapsedMilliseconds}ms");

        // Step 2: SIMD line detection
        var t1 = sw.ElapsedMilliseconds;
        var lineSpans = FastLineSplitter.FindLines(data, data.Length);
        Console.WriteLine($"2. FindLines (SIMD): {sw.ElapsedMilliseconds - t1}ms, {lineSpans.Count:N0} lines");

        // Step 3: Build LineCollection (fast path)
        var t2 = sw.ElapsedMilliseconds;
        var lineCollection = new LineCollection(data, data.Length, Encoding.UTF8);
        Console.WriteLine($"3. LineCollection ctor: {sw.ElapsedMilliseconds - t2}ms");

        // Step 4: LineNumbersInCollection (first access) - THIS IS THE KEY BOTTLENECK
        var t3 = sw.ElapsedMilliseconds;
        var nums = lineCollection.LineNumbersInCollection;
        Console.WriteLine($"4. LineNumbersInCollection: {sw.ElapsedMilliseconds - t3}ms, length={nums.Length:N0}");

        // Step 5: FilteredLines (empty filter list)
        var t4 = sw.ElapsedMilliseconds;
        var emptyFilters = new System.Collections.ArrayList();
        var filteredLines = new LineCollection(lineCollection, emptyFilters);
        Console.WriteLine($"5. FilteredLines ctor: {sw.ElapsedMilliseconds - t4}ms, count={filteredLines.Count:N0}");

        // Step 6: FilteredLines LineNumbersInCollection
        var t5 = sw.ElapsedMilliseconds;
        var filteredNums = filteredLines.LineNumbersInCollection;
        Console.WriteLine($"6. FilteredLines.Nums: {sw.ElapsedMilliseconds - t5}ms, length={filteredNums.Length:N0}");

        // Step 7: MeasureText (simulating HorizontalExtent calc)
        var t6 = sw.ElapsedMilliseconds;
        var testFont = new System.Drawing.Font("Consolas", 10);
        string wideText = new string('宽', Math.Min(32000, lineCollection.MaxDisplayWidth));
        var size = System.Windows.Forms.TextRenderer.MeasureText(wideText, testFont);
        Console.WriteLine($"7. MeasureText(32000 chars): {sw.ElapsedMilliseconds - t6}ms, width={size.Width}");

        // Step 8: GetLineText for first 100 lines (simulating OnDrawItem)
        var t7 = sw.ElapsedMilliseconds;
        for (int i = 1; i <= 100 && i <= lineCollection.Count; i++)
        {
            var meta = lineCollection.GetLineMetaDataString(i, 7, false);
            var text = lineCollection.GetLineDisplayString(i, 0, false);
        }
        Console.WriteLine($"8. GetLineDisplayString x100: {sw.ElapsedMilliseconds - t7}ms");

        Console.WriteLine($"\nTotal: {sw.ElapsedMilliseconds}ms");
    }
}