using System.Collections.Frozen;
using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]

static class Program
{
    static readonly FrozenSet<string> _invalidWords = [
        "格连商店",
        "杂货小物",
        "缤纷园艺",
        "星球建设"];
    static readonly HashSet<string> _strSet = [];
    static void Main()
    {
        ClipboardListener.ClipboardChanged += OnClipboardChanged;
        ClipboardListener.Start();
        Console.WriteLine("剪贴板监听已启动。");
        while (Console.ReadLine() is not null)
        {
            Console.WriteLine();
            foreach (string s in _strSet)
                Console.WriteLine(s);
            Console.WriteLine();
            _strSet.Clear();
        }
        ClipboardListener.Stop();
    }
    static void OnClipboardChanged(string? text)
    {
        if (text is null)
            return;
        Console.WriteLine($"[{DateTime.Now:O}] 剪贴板变化");
        foreach (ReadOnlySpan<char> line in text.EnumerateLines())
        {
            ReadOnlySpan<char> span = line.Trim();
            if (!ShouldRecord(span))
                continue;
            _strSet.GetAlternateLookup<ReadOnlySpan<char>>().Add(span);
        }
    }
    static bool ShouldRecord(scoped ReadOnlySpan<char> span)
    {
        if (span.IsEmpty)
            return false;
        if (!span.ContainsAnyInRange((char)128, char.MaxValue))
            return false;
        if (_invalidWords.GetAlternateLookup<ReadOnlySpan<char>>().Contains(span))
            return false;
        return true;
    }
}