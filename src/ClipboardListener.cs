using System.ComponentModel;
using System.Runtime.InteropServices;

static partial class ClipboardListener
{
    private static Thread? _thread;
    private static nint _hwnd;
    private static uint _threadId;
    private static bool _stopped;
    private static readonly ManualResetEventSlim _ready = new(false);
    public static event Action<string?>? ClipboardChanged;
    public static void Start()
    {
        if (_thread != null)
            throw new InvalidOperationException("已经启动");
        _thread = new(MessageLoop)
        {
            IsBackground = true,
            Name = "ClipboardListener"
        };
        _thread.Start();
        _ready.Wait();
    }
    private static void MessageLoop()
    {
        _threadId = GetCurrentThreadId();
        unsafe
        {
            fixed (char* classNamePtr = "ClipboardListenerWindow")
            {
                WNDCLASS wc = new()
                {
                    lpfnWndProc = &WindowProc,
                    lpszClassName = classNamePtr,
                    hInstance = GetModuleHandleW(0)
                };
                ushort atom = RegisterClassW(ref wc);
                if (atom == 0)
                    throw new Win32Exception(Marshal.GetLastWin32Error());

                const uint WS_POPUP = 0x80000000;
                _hwnd = CreateWindowExW(0, classNamePtr, classNamePtr, WS_POPUP, 0, 0, 0, 0, 0, 0, wc.hInstance, 0);
            }
        }
        if (_hwnd == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (!AddClipboardFormatListener(_hwnd))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        _ready.Set();
        try
        {
            while (GetMessageW(out MSG msg, 0, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessageW(ref msg);
            }
        }
        finally
        {
            RemoveClipboardFormatListener(_hwnd);
            DestroyWindow(_hwnd);
            _hwnd = 0;
        }
    }
    public static void Stop()
    {
        if (_stopped)
            return;
        _stopped = true;
        if (_hwnd != 0)
        {
            PostThreadMessage(_threadId, 0x0012, 0, 0);
        }
        _thread?.Join();
        _ready.Dispose();
    }
    private static nint WindowProc(
        nint hwnd,
        uint msg,
        nint wParam,
        nint lParam)
    {
        const uint WM_CLIPBOARDUPDATE = 0x031D;
        const uint WM_CLOSE = 0x0010;
        const uint WM_DESTROY = 0x0002;
        switch (msg)
        {
            case WM_CLIPBOARDUPDATE:
                string? text = ReadClipboardText();
                ClipboardChanged?.Invoke(text);
                return 0;
            case WM_CLOSE:
                RemoveClipboardFormatListener(hwnd);
                DestroyWindow(hwnd);
                return 0;
            case WM_DESTROY:
                PostQuitMessage(0);
                return 0;
            default:
                return DefWindowProcW(hwnd, msg, wParam, lParam);
        }
    }
    private static string? ReadClipboardText()
    {
        if (!OpenClipboard(0))
            return null;
        try
        {
            const uint CF_UNICODETEXT = 13;
            nint handle = GetClipboardData(CF_UNICODETEXT);
            if (handle == 0)
                return null;
            nint pointer = GlobalLock(handle);
            if (pointer == 0)
                return null;
            try
            {
                return Marshal.PtrToStringUni(pointer);
            }
            finally
            {
                GlobalUnlock(handle);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WNDCLASS
    {
        public uint style;
        public unsafe delegate*<nint, uint, nint, nint, nint> lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public unsafe char* lpszMenuName;
        public unsafe char* lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public nint hwnd;
        public uint message;
        public nint wParam;
        public nint lParam;
        public uint time;
        public POINT pt;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial ushort RegisterClassW(ref WNDCLASS lpWndClass);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static unsafe partial nint CreateWindowExW(
        uint dwExStyle,
        char* lpClassName,
        char* lpWindowName,
        uint dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        nint hWndParent,
        nint hMenu,
        nint hInstance,
        nint lpParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AddClipboardFormatListener(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RemoveClipboardFormatListener(nint hwnd);

    [LibraryImport("user32.dll")]
    private static partial nint DefWindowProcW(nint hwnd, uint msg, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial int GetMessageW(out MSG msg, nint hwnd, uint min, uint max);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(ref MSG msg);

    [LibraryImport("user32.dll")]
    private static partial nint DispatchMessageW(ref MSG msg);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostThreadMessage(
        uint threadId, uint msg, nint wParam, nint lParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("user32.dll")]
    private static partial nint GetClipboardData(uint format);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalLock(nint hMem);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(nint hMem);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetModuleHandleW(nint lpModuleName);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();
}