using System;
using System.IO;

internal static class WindowFrameTests {
    internal static void Run() {
        foreach (var s in new[]{"chrome","msedge.exe","Notepad.EXE","Code - Insiders","계산기","hwnd:12345","screen"})
            if (!WindowFrame.ValidTarget(s)) throw new Exception("잘못 거부된 캡처 대상 " + s);
        foreach (var s in new[]{null,""," "," screen","screen ","SCREEN","-all","*","*.exe","../x","C:\\x.exe",
                "foo\n","x:1","hwnd:","hwnd:0","hwnd:-1","hwnd:0x42","hwnd:4294967296","hwnd:١٢","hwnd:123\n"})
            if (WindowFrame.ValidTarget(s)) throw new Exception("잘못 허용된 캡처 대상 " + s);

        var one = new IntPtr(111);
        if (WindowFrame.SingleWindow(new[]{one}) != one) throw new Exception("창 선택 실패");
        Reject(new IntPtr[0], null);
        Reject(new[]{one, new IntPtr(222)}, "hwnd:222");
    }

    static void Reject(IntPtr[] windows, string expected) {
        try { WindowFrame.SingleWindow(windows); }
        catch (IOException ex) {
            if (expected != null && !ex.Message.Contains(expected)) throw;
            return;
        }
        throw new Exception("대상 창을 하나로 결정할 수 없는데 선택했습니다.");
    }
}
