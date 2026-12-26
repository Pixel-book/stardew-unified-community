using System.Runtime.InteropServices;

namespace Unified.Desktop;

// The native part owns only AppKit/WebKit. Every JS request follows the same C# path as Windows.
internal sealed class MacShell : IShell
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Handler(IntPtr text);
    private const string Library="libUnifiedView.dylib";
    [DllImport(Library)] private static extern int su_run([MarshalAs(UnmanagedType.LPUTF8Str)]string page,Handler handler,int check);
    [DllImport(Library)] private static extern void su_eval([MarshalAs(UnmanagedType.LPUTF8Str)]string script);
    [DllImport(Library)] private static extern void su_playing(int active);
    [DllImport(Library)] private static extern IntPtr su_choose(int folder);
    [DllImport(Library)] private static extern void su_free(IntPtr result);
    [DllImport(Library)] private static extern void su_error([MarshalAs(UnmanagedType.LPUTF8Str)]string message);

    public MacShell()
    {
        NativeLibrary.SetDllImportResolver(typeof(MacShell).Assembly,(lib,_,_)=>lib==Library?
            NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory,Library)):IntPtr.Zero);
    }
    public int Run(string page,Action<string> receive,bool check)
    {
        Handler h=p=>{
            try {receive(Marshal.PtrToStringUTF8(p)??"");}
            catch(Exception) { Error("启动器消息无效。"); }
        };
        var result=su_run(page,h,check?1:0);
        GC.KeepAlive(h);
        return result;
    }
    public void Eval(string script)=>su_eval(script);
    public void Playing(bool value)=>su_playing(value?1:0);
    public void Error(string msg)=>su_error(msg);
    public string? Choose(bool folder)
    {
        var p=su_choose(folder?1:0);
        if(p==IntPtr.Zero)return null;
        try{return Marshal.PtrToStringUTF8(p);}
        finally{su_free(p);}
    }
}
