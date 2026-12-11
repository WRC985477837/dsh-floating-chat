// Native controller for the existing DSH desktop window. No injection, global
// keyboard hook, executable patch, network listener or external dependencies.
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace FloatingChat {
  public sealed class Preferences {
    public int opacity { get; set; }
    public bool alwaysOnTop { get; set; }
    public bool snapEnabled { get; set; }
    public string snapMode { get; set; }
    public int snapDistance { get; set; }
    public int margin { get; set; }
    public bool remember { get; set; }
    public bool hotkey { get; set; }
    public string shortcut { get; set; }
    public string modeShortcut { get; set; }
    public string rescueShortcut { get; set; }
    public Preferences() {
      opacity=85; alwaysOnTop=true; snapEnabled=true; snapMode="edge";
      snapDistance=20; margin=0; remember=true; hotkey=true;
      shortcut="Ctrl+Shift+Space"; modeShortcut="Ctrl+Alt+Shift+F11"; rescueShortcut="Ctrl+Alt+Shift+F10";
    }
  }
  public sealed class SavedBounds {
    public int x { get; set; }
    public int y { get; set; }
    public int width { get; set; }
    public int height { get; set; }
    public int dpi { get; set; }
    public string anchor { get; set; }
  }
  public sealed class SavedConfig {
    public Preferences prefs { get; set; }
    public int revision { get; set; }
    public SavedBounds bounds { get; set; }
    public SavedConfig() { prefs=new Preferences(); }
  }
  internal static class Win {
    public const int GWL_STYLE=-16, GWL_EXSTYLE=-20, WS_EX_TOPMOST=8, WS_EX_LAYERED=0x80000;
    public const int WS_CAPTION=0x00C00000, WS_THICKFRAME=0x00040000, WS_SYSMENU=0x00080000,
      WS_MINIMIZEBOX=0x00020000, WS_MAXIMIZEBOX=0x00010000, WS_POPUP=unchecked((int)0x80000000);
    public const uint SWP_NOSIZE=1, SWP_NOMOVE=2, SWP_NOZORDER=4,
      SWP_NOACTIVATE=16, SWP_FRAMECHANGED=32, SWP_NOSENDCHANGING=0x400;
    public const int SW_MINIMIZE=6, SW_RESTORE=9, SW_SHOW=5;
    public const uint LWA_ALPHA=2, WM_HOTKEY=0x312, PM_REMOVE=1, MOD_NOREPEAT=0x4000;
    public static readonly IntPtr TOPMOST=new IntPtr(-1), NOTOPMOST=new IntPtr(-2);
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X,Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT {
      public int L,T,R,B;
      public RECT(int l,int t,int r,int b) { L=l;T=t;R=r;B=b; }
      public int W { get { return R-L; } }
      public int H { get { return B-T; } }
    }
    [StructLayout(LayoutKind.Sequential)] public struct WINDOWPLACEMENT {
      public int length, flags, showCmd; public POINT min,max; public RECT normal;
    }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO {
      public int cbSize; public RECT monitor,work; public uint flags;
    }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct PROCESSENTRY32 {
      public uint dwSize,cntUsage,th32ProcessID;
      public UIntPtr th32DefaultHeapID;
      public uint th32ModuleID,cntThreads,th32ParentProcessID;
      public int pcPriClassBase; public uint dwFlags;
      [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string szExeFile;
    }
    [StructLayout(LayoutKind.Sequential)] public struct MSG {
      public IntPtr hwnd; public uint message; public UIntPtr wParam;
      public IntPtr lParam; public uint time; public POINT pt; public uint lPrivate;
    }
    public delegate bool EnumProc(IntPtr hwnd, IntPtr arg);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb,IntPtr arg);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h,StringBuilder name,int max);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h,StringBuilder name,int max);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out RECT rect);
    [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h,ref WINDOWPLACEMENT wp);
    [DllImport("user32.dll")] public static extern bool SetWindowPlacement(IntPtr h,ref WINDOWPLACEMENT wp);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] public static extern int GetWindowLong(IntPtr h,int i);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW",SetLastError=true)] public static extern int SetWindowLong(IntPtr h,int i,int value);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int hh,uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool GetLayeredWindowAttributes(IntPtr h,out uint key,out byte alpha,out uint flags);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromRect(ref RECT r,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr h,ref MONITORINFO mi);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m,int type,out uint x,out uint y);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] public static extern bool PeekMessage(out MSG m,IntPtr h,uint min,uint max,uint remove);
    [DllImport("kernel32.dll")] public static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern bool Process32First(IntPtr s,ref PROCESSENTRY32 pe);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern bool Process32Next(IntPtr s,ref PROCESSENTRY32 pe);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] public static extern void SetLastError(uint error);
  }
  public sealed class Controller {
    readonly int hostPid;
    readonly string statePath;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly ConcurrentQueue<string> queue=new ConcurrentQueue<string>();
    volatile bool eof=false;
    SavedConfig config;
    IntPtr target=IntPtr.Zero;
    uint targetPid, targetThread;
    IntPtr rememberedWindow=IntPtr.Zero;
    uint rememberedPid, rememberedThread;
    long rememberedStart;
    string rememberedClass="";
    Win.WINDOWPLACEMENT originalPlacement;
    int originalExStyle, originalStyle;
    bool frameChanged=false, layoutReady=false;
    int captureStart=0;bool capturing=false;
    bool originalLayeredReadable;
    uint originalColorKey, originalAlphaFlags;
    byte originalAlpha;
    string anchor="", warning="";
    bool hotkeyRegistered=false, modeHotkeyRegistered=false, rescueHotkeyRegistered=false;
    const int HotkeyId=0x44F, ModeHotkeyId=0x451, RescueHotkeyId=0x452;
    string gesture="";
    Win.POINT gestureCursor;
    Win.RECT gestureDesired, hiddenBounds, settleBounds;
    bool hasHiddenBounds=false, changed=false, awaitingSettle=false;
    int gestureMinW, gestureMinH, settleAt;
    // Native border fallback: never feeds back into magnetic snap.
    bool previousDown=false, nativeTracking=false;
    string nativeEdge="";
    Win.POINT nativeCursor;
    Win.RECT nativeStart;
    int nativeMinW,nativeMinH;
    Controller(int pid,string path) { hostPid=pid;statePath=path;Load(); }
    static int Clamp(int x,int lo,int hi) { return Math.Max(lo,Math.Min(x,Math.Max(lo,hi))); }
    static bool Equal(Win.RECT a,Win.RECT b) { return a.L==b.L&&a.T==b.T&&a.R==b.R&&a.B==b.B; }
    static bool SizeChanged(Win.RECT a,Win.RECT b) { return Math.Abs(a.W-b.W)>2||Math.Abs(a.H-b.H)>2; }
    static bool ValidPosition(string s) {
      return s=="left"||s=="right"||s=="top"||s=="bottom"||
        s=="top-left"||s=="top-right"||s=="bottom-left"||s=="bottom-right";
    }
    static int Num(Dictionary<string,object> d,string key,int current,int min,int max) {
      object v; if(!d.TryGetValue(key,out v)||v==null||!(v is int||v is long||v is decimal||v is double)) return current;
      try { return Clamp(Convert.ToInt32(v),min,max); } catch { return current; }
    }
    static bool Bool(Dictionary<string,object> d,string k,bool cur) {
      object v; return d.TryGetValue(k,out v)&&v is bool?(bool)v:cur;
    }
    static string Str(Dictionary<string,object> d,string k,string cur) {
      object v;return d.TryGetValue(k,out v)&&v is string?(string)v:cur;
    }
    // String format mirrors the UI recorder; no arbitrary key injection.
    static bool ParseShortcut(string value,out uint mods,out uint key,out string canonical) {
      mods=0; key=0; canonical="";
      if(String.IsNullOrEmpty(value)||value.Length>80)return false;
      string[] parts=value.Split('+');
      if(parts.Length<2||parts.Length>5)return false;
      for(int i=0;i<parts.Length-1;i++) {
        uint bit=0;
        switch(parts[i]) {
          case "Ctrl":bit=2;break;case "Alt":bit=1;break;
          case "Shift":bit=4;break;case "Win":bit=8;break;default:return false;
        }
        if((mods&bit)!=0)return false;mods|=bit;
      }
      // Don't steal Shift+letter or Shift+Space from ordinary typing.
      if((mods&11u)==0)return false;
      string k=parts[parts.Length-1];
      if(k.Length==1&&((k[0]>='A'&&k[0]<='Z')||(k[0]>='0'&&k[0]<='9')))key=k[0];
      else if(k.Length>=2&&k[0]=='F') {
        int n;if(!Int32.TryParse(k.Substring(1),out n)||n<1||n>24||n==12||k!="F"+n)return false;
        key=(uint)(0x70+n-1);
      } else if(k.StartsWith("Num",StringComparison.Ordinal)&&k.Length==4&&k[3]>='0'&&k[3]<='9')key=(uint)(0x60+k[3]-'0');
      else {
        var keys=new Dictionary<string,uint>{
          {"Space",0x20},{"Tab",0x09},{"Enter",0x0D},{"Escape",0x1B},{"Backspace",0x08},
          {"Left",0x25},{"Up",0x26},{"Right",0x27},{"Down",0x28},
          {"Home",0x24},{"End",0x23},{"PageUp",0x21},{"PageDown",0x22},
          {"Insert",0x2D},{"Delete",0x2E},
          {"Semicolon",0xBA},{"Equal",0xBB},{"Comma",0xBC},{"Minus",0xBD},
          {"Period",0xBE},{"Slash",0xBF},{"Backquote",0xC0},
          {"BracketLeft",0xDB},{"Backslash",0xDC},{"BracketRight",0xDD},{"Quote",0xDE},
          {"NumAdd",0x6B},{"NumSubtract",0x6D},{"NumMultiply",0x6A},{"NumDivide",0x6F},{"NumDecimal",0x6E}
        };
        if(!keys.TryGetValue(k,out key))return false;
      }
      var bits=new List<string>();
      if((mods&2)!=0)bits.Add("Ctrl");if((mods&1)!=0)bits.Add("Alt");
      if((mods&4)!=0)bits.Add("Shift");if((mods&8)!=0)bits.Add("Win");
      bits.Add(k);canonical=String.Join("+",bits.ToArray());return true;
    }
    static string NormalizeShortcut(string value,string fallback) {
      uint mods,key;string canonical;
      return ParseShortcut(value,out mods,out key,out canonical)?canonical:fallback;
    }
    void Sanitize() {
      if(config==null)config=new SavedConfig();
      if(config.prefs==null)config.prefs=new Preferences();
      Preferences p=config.prefs;
      p.opacity=Clamp(p.opacity,20,100);
      p.snapEnabled=true;p.snapMode="edge";p.snapDistance=20;p.margin=0;p.hotkey=true;
      p.shortcut=NormalizeShortcut(p.shortcut,"Ctrl+Shift+Space");
      p.modeShortcut=NormalizeShortcut(p.modeShortcut,"Ctrl+Alt+Shift+F11");
      p.rescueShortcut=NormalizeShortcut(p.rescueShortcut,"Ctrl+Alt+Shift+F10");
      if(p.shortcut==p.modeShortcut||p.shortcut==p.rescueShortcut||p.modeShortcut==p.rescueShortcut) {
        p.shortcut="Ctrl+Shift+Space";p.modeShortcut="Ctrl+Alt+Shift+F11";p.rescueShortcut="Ctrl+Alt+Shift+F10";
      }
      if(config.revision<3) { config.bounds=null;config.revision=3; }
      if(config.bounds!=null) {
        SavedBounds b=config.bounds;
        if(b.width<100||b.width>20000||b.height<100||b.height>20000||Math.Abs((long)b.x)>100000||Math.Abs((long)b.y)>100000)config.bounds=null;
        else { b.dpi=Clamp(b.dpi,48,768);b.anchor=""; }
      }
    }
    void Load() {
      try { config=json.Deserialize<SavedConfig>(File.ReadAllText(statePath)); }
      catch { config=new SavedConfig(); }
      Sanitize();
    }
    void Save() {
      try {
        string dir=Path.GetDirectoryName(statePath);Directory.CreateDirectory(dir);
        string temp=statePath+"."+Process.GetCurrentProcess().Id+".tmp";
        File.WriteAllText(temp,json.Serialize(config),new UTF8Encoding(false));
        if(File.Exists(statePath))File.Replace(temp,statePath,null);
        else File.Move(temp,statePath);
      } catch { warning="Settings could not be saved."; }
    }
    void UpdatePrefs(Dictionary<string,object> d) {
      Preferences p=config.prefs;
      string old=json.Serialize(p);
      p.opacity=Num(d,"opacity",p.opacity,20,100);
      p.alwaysOnTop=Bool(d,"alwaysOnTop",p.alwaysOnTop);
      p.remember=Bool(d,"remember",p.remember);
      // Apply all shortcut changes transactionally, including conflicts with other apps.
      try {
        foreach(string field in new string[]{"shortcut","modeShortcut","rescueShortcut"}) {
          if(!d.ContainsKey(field))continue;
          string value=Str(d,field,"");uint mods,key;string canonical;
          if(!ParseShortcut(value,out mods,out key,out canonical))throw new InvalidOperationException("Unsupported shortcut: use Ctrl, Alt or Win with a supported key; F12 is reserved.");
          if(field=="shortcut")p.shortcut=canonical;
          else if(field=="modeShortcut")p.modeShortcut=canonical;
          else p.rescueShortcut=canonical;
        }
        if(p.shortcut==p.modeShortcut||p.shortcut==p.rescueShortcut||p.modeShortcut==p.rescueShortcut)
          throw new InvalidOperationException("Shortcuts must be different.");
        Preferences previous=json.Deserialize<Preferences>(old);
        if(p.shortcut!=previous.shortcut||p.modeShortcut!=previous.modeShortcut||p.rescueShortcut!=previous.rescueShortcut) {
          Hotkey(true);
          if((p.shortcut!=previous.shortcut&&!hotkeyRegistered)||
             (p.modeShortcut!=previous.modeShortcut&&!modeHotkeyRegistered)||
             (p.rescueShortcut!=previous.rescueShortcut&&!rescueHotkeyRegistered))
            throw new InvalidOperationException("Shortcut is unavailable or used by another application. Previous shortcut retained.");
        }
      } catch {
        config.prefs=json.Deserialize<Preferences>(old);Hotkey(true);throw;
      }
      Sanitize();
      if(!p.remember)config.bounds=null;
      Save();
    }
    static Dictionary<uint,Win.PROCESSENTRY32> ProcessTree() {
      var result=new Dictionary<uint,Win.PROCESSENTRY32>();
      IntPtr s=Win.CreateToolhelp32Snapshot(2,0);
      if(s==new IntPtr(-1))return result;
      try {
        Win.PROCESSENTRY32 p=new Win.PROCESSENTRY32();
        p.dwSize=(uint)Marshal.SizeOf(typeof(Win.PROCESSENTRY32));
        if(Win.Process32First(s,ref p))do {
          result[p.th32ProcessID]=p;
          p.dwSize=(uint)Marshal.SizeOf(typeof(Win.PROCESSENTRY32));
        } while(Win.Process32Next(s,ref p));
      } finally { Win.CloseHandle(s); }
      return result;
    }
    static bool DesktopName(string exe) {
      string s=Path.GetFileNameWithoutExtension(exe??"").ToLowerInvariant().Replace(" ","").Replace("-","").Replace("_","");
      return s=="deepseekharness"||s=="deepseekharnessdesktop"||s=="dshnext"||s=="dshdesktop"||s=="harness"||s=="dsh";
    }
    static string WindowClass(IntPtr h) {
      var cls=new StringBuilder(256);
      return Win.GetClassName(h,cls,cls.Capacity)>0?cls.ToString():"";
    }
    static long ProcessStart(uint pid) {
      if(pid==0)return 0;
      try {
        using(Process p=Process.GetProcessById((int)pid)) {
          return p.HasExited?0:p.StartTime.ToUniversalTime().Ticks;
        }
      } catch {return 0;}
    }
    static bool SameProcess(uint aPid,long aStart,uint bPid,long bStart) {
      return aPid!=0&&aPid==bPid&&aStart>0&&aStart==bStart;
    }
    static bool SameWindowIdentity(IntPtr a,uint aPid,uint aThread,long aStart,string aClass,
                                   IntPtr b,uint bPid,uint bThread,long bStart,string bClass) {
      return a!=IntPtr.Zero&&a==b&&aThread!=0&&aThread==bThread&&
        SameProcess(aPid,aStart,bPid,bStart)&&
        !String.IsNullOrEmpty(aClass)&&String.Equals(aClass,bClass,StringComparison.Ordinal)&&
        aClass.StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal);
    }
    void RememberWindow(IntPtr h) {
      uint pid;uint thread=Win.GetWindowThreadProcessId(h,out pid);
      string cls=WindowClass(h);long start=ProcessStart(pid);
      if(h==IntPtr.Zero||thread==0||start==0||!cls.StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return;
      rememberedWindow=h;rememberedPid=pid;rememberedThread=thread;
      rememberedStart=start;rememberedClass=cls;
    }
    bool RememberedWindowValid() {
      if(rememberedWindow==IntPtr.Zero||!Win.IsWindow(rememberedWindow)||
         Win.GetAncestor(rememberedWindow,2)!=rememberedWindow)return false;
      uint pid;uint thread=Win.GetWindowThreadProcessId(rememberedWindow,out pid);
      return SameWindowIdentity(rememberedWindow,rememberedPid,rememberedThread,rememberedStart,rememberedClass,
        rememberedWindow,pid,thread,ProcessStart(pid),WindowClass(rememberedWindow));
    }
    static IntPtr SelectCandidate(List<IntPtr> choices,IntPtr foreground) {
      if(choices.Contains(foreground))return foreground;
      // No guessing when more than one possible main window is open.
      return choices.Count==1?choices[0]:IntPtr.Zero;
    }
    IntPtr Discover() {
      // On re-entry, reuse the exact window previously verified by the
      // DSH process ancestry check. The caption can be empty after a
      // frameless transition and the window may briefly be hidden.
      if(RememberedWindowValid())return rememberedWindow;

      var tree=ProcessTree();
      var ancestors=new Dictionary<uint,Win.PROCESSENTRY32>();
      uint pid=(uint)hostPid;
      for(int i=0;i<20&&pid>0;i++) {
        Win.PROCESSENTRY32 p;
        if(!tree.TryGetValue(pid,out p)||ancestors.ContainsKey(pid))break;
        ancestors[pid]=p;pid=p.th32ParentProcessID;
      }
      // A desktop process may replace its HWND during restore. Retain the
      // verified process only while its PID AND creation time still match.
      // Never locate an unrelated application's window by its title.
      bool trustedProcess=SameProcess(rememberedPid,rememberedStart,rememberedPid,ProcessStart(rememberedPid));
      var trustedChoices=new List<IntPtr>();
      var choices=new List<IntPtr>();
      var untitledChoices=new List<IntPtr>();
      Win.EnumWindows(delegate(IntPtr h,IntPtr unused) {
        uint owner; Win.GetWindowThreadProcessId(h,out owner);
        Win.PROCESSENTRY32 p;
        bool trusted=trustedProcess&&owner==rememberedPid;
        if(!trusted&&(!ancestors.TryGetValue(owner,out p)||!DesktopName(p.szExeFile)))return true;
        if(!Win.IsWindowVisible(h)||Win.IsIconic(h)||Win.GetWindow(h,4)!=IntPtr.Zero||
           Win.GetAncestor(h,2)!=h)return true;
        Win.RECT r;if(!Win.GetWindowRect(h,out r)||r.W<200||r.H<150)return true;
        string cls=WindowClass(h);
        if(!cls.StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return true;
        if(trusted) {
          // Require the same native window class for a recreated handle.
          if(String.Equals(cls,rememberedClass,StringComparison.Ordinal))trustedChoices.Add(h);
        } else {
          var title=new StringBuilder(512);
          if(Win.GetWindowText(h,title,title.Capacity)>0)choices.Add(h);
          else untitledChoices.Add(h);
        }
        return true;
      },IntPtr.Zero);
      IntPtr fg=Win.GetForegroundWindow();
      if(fg!=IntPtr.Zero)fg=Win.GetAncestor(fg,2);
      IntPtr candidate=SelectCandidate(trustedChoices,fg);
      if(candidate!=IntPtr.Zero)return candidate;
      if(trustedChoices.Count>1)return IntPtr.Zero;
      if(untitledChoices.Contains(fg))return fg;
      return SelectCandidate(choices,fg);
    }
    bool Valid() {
      if(target==IntPtr.Zero||!Win.IsWindow(target))return false;
      uint pid;uint thread=Win.GetWindowThreadProcessId(target,out pid);
      return pid==targetPid&&thread!=0&&thread==targetThread&&
        Win.GetAncestor(target,2)==target;
    }
    bool ReadRect(out Win.RECT r) {
      r=new Win.RECT();return Valid()&&Win.GetWindowRect(target,out r)&&r.W>0&&r.H>0;
    }
    static IntPtr Monitor(Win.RECT r) { return Win.MonitorFromRect(ref r,2); }
    static Win.RECT Work(Win.RECT r) {
      Win.MONITORINFO m=new Win.MONITORINFO();m.cbSize=Marshal.SizeOf(typeof(Win.MONITORINFO));
      if(!Win.GetMonitorInfo(Monitor(r),ref m))throw new InvalidOperationException("Monitor work area unavailable");
      return m.work;
    }
    int Dpi() {
      try { uint n=Win.GetDpiForWindow(target);if(n>=48&&n<=768)return (int)n; } catch {}
      return 96;
    }
    int MonitorDpi(Win.RECT r) {
      try { uint x,y;if(Win.GetDpiForMonitor(Monitor(r),0,out x,out y)==0&&x>=48&&x<=768)return (int)x; } catch {}
      return Dpi();
    }
    static int Px(int dip,int dpi) { return (int)Math.Round(dip*dpi/96.0); }
    // Geometry stays in physical pixels. The user's settings are logical pixels.
    static Win.RECT Place(Win.RECT r,Win.RECT work,int margin,string pos,bool centerSingle) {
      int w=Math.Min(r.W,work.W),h=Math.Min(r.H,work.H);
      int mx=Math.Min(margin,Math.Max(0,(work.W-w)/2));
      int my=Math.Min(margin,Math.Max(0,(work.H-h)/2));
      int x=Clamp(r.L,work.L,work.R-w),y=Clamp(r.T,work.T,work.B-h);
      if(pos.Contains("left"))x=work.L+mx;
      if(pos.Contains("right"))x=work.R-mx-w;
      if(pos.Contains("top"))y=work.T+my;
      if(pos.Contains("bottom"))y=work.B-my-h;
      if(centerSingle&&(pos=="left"||pos=="right"))y=work.T+(work.H-h)/2;
      if(centerSingle&&(pos=="top"||pos=="bottom"))x=work.L+(work.W-w)/2;
      return new Win.RECT(x,y,x+w,y+h);
    }
    static string Detect(Win.RECT r,Win.RECT work,int distance,int margin,string mode) {
      int dl=Math.Min(Math.Abs(r.L-work.L),Math.Abs(r.L-work.L-margin));
      int dr=Math.Min(Math.Abs(work.R-r.R),Math.Abs(work.R-margin-r.R));
      int dt=Math.Min(Math.Abs(r.T-work.T),Math.Abs(r.T-work.T-margin));
      int db=Math.Min(Math.Abs(work.B-r.B),Math.Abs(work.B-margin-r.B));
      string x=Math.Min(dl,dr)<=distance?(dl<=dr?"left":"right"):"";
      string y=Math.Min(dt,db)<=distance?(dt<=db?"top":"bottom"):"";
      if(mode=="corner"&&(x==""||y==""))return "";
      if(mode=="edge"&&x!=""&&y!="")return Math.Min(dl,dr)<=Math.Min(dt,db)?x:y;
      return y!=""?(x!=""?y+"-"+x:y):x;
    }
    void ChangeFrame(bool compact) {
      if(!Valid())return;
      int current=Win.GetWindowLong(target,Win.GWL_STYLE);
      const int frameMask=Win.WS_CAPTION|Win.WS_THICKFRAME|Win.WS_SYSMENU|Win.WS_MINIMIZEBOX|Win.WS_MAXIMIZEBOX|Win.WS_POPUP;
      int style=compact?((current&~frameMask)|Win.WS_POPUP):((current&~frameMask)|(originalStyle&frameMask));
      // SetWindowLong returns the old value; zero can be a valid return.
      Win.SetLastError(0);
      int previous=Win.SetWindowLong(target,Win.GWL_STYLE,style);
      if(previous==0&&Marshal.GetLastWin32Error()!=0)
        throw new InvalidOperationException("Cannot change native window frame.");
      frameChanged=compact;
      if(!Win.SetWindowPos(target,IntPtr.Zero,0,0,0,0,Win.SWP_FRAMECHANGED|Win.SWP_NOMOVE|Win.SWP_NOSIZE|Win.SWP_NOZORDER|Win.SWP_NOACTIVATE|Win.SWP_NOSENDCHANGING))
        throw new InvalidOperationException("Cannot refresh native window frame.");
    }
    void Move(Win.RECT r,bool size) {
      if(!Valid())return;
      Win.RECT actual;
      if(!ReadRect(out actual))return;
      // Never submit an unchanged size; do not ask Windows for a native resize
      // during movement, including the final magnetic edge alignment.
      bool move=actual.L!=r.L||actual.T!=r.T;
      bool resize=size&&(actual.W!=r.W||actual.H!=r.H);
      if(!move&&!resize)return;
      uint flags=Win.SWP_NOACTIVATE|Win.SWP_NOZORDER|Win.SWP_NOSENDCHANGING;
      if(!move)flags|=Win.SWP_NOMOVE;
      if(!resize)flags|=Win.SWP_NOSIZE;
      if(!Win.SetWindowPos(target,IntPtr.Zero,r.L,r.T,Math.Max(1,r.W),Math.Max(1,r.H),flags))
        throw new InvalidOperationException("SetWindowPos failed: "+Marshal.GetLastWin32Error());
    }
    static Win.RECT ResizeStep(Win.RECT r,string edge,int dx,int dy,int minW,int minH) {
      // Incremental cursor deltas, rather than the original press position:
      // reversing direction at the minimum immediately grows the window.
      if(edge.Contains("w"))r.L=Math.Min(r.R-minW,r.L+dx);
      if(edge.Contains("e"))r.R=Math.Max(r.L+minW,r.R+dx);
      if(edge.Contains("n"))r.T=Math.Min(r.B-minH,r.T+dy);
      if(edge.Contains("s"))r.B=Math.Max(r.T+minH,r.B+dy);
      return r;
    }
    static Win.RECT MoveOnlyPlace(Win.RECT r,Win.RECT work,string pos) {
      // Placement must not silently resize a window on a smaller display.
      int x=r.W<=work.W?Clamp(r.L,work.L,work.R-r.W):work.L;
      int y=r.H<=work.H?Clamp(r.T,work.T,work.B-r.H):work.T;
      if(pos=="left")x=work.L;
      if(pos=="right"&&r.W<=work.W)x=work.R-r.W;
      if(pos=="top")y=work.T;
      if(pos=="bottom"&&r.H<=work.H)y=work.B-r.H;
      return new Win.RECT(x,y,x+r.W,y+r.H);
    }
    static string EdgeAt(Win.RECT r,Win.POINT pt,int inset) {
      if(pt.X<r.L||pt.X>=r.R||pt.Y<r.T||pt.Y>=r.B)return "";
      string h=pt.X-r.L<inset?"w":r.R-pt.X<=inset?"e":"";
      string v=pt.Y-r.T<inset?"n":r.B-pt.Y<=inset?"s":"";
      return v+h;
    }
    void ReportResize(Win.RECT expected) {
      Win.RECT actual;
      if(!ReadRect(out actual))return;
      if(Math.Abs(actual.W-expected.W)>4||Math.Abs(actual.H-expected.H)>4)
        warning="DSH desktop rejected the requested size. Try the inset resize handles.";
      else if(warning=="DSH desktop rejected the requested size. Try the inset resize handles."||
              warning=="The desktop shell enforces a larger minimum window size."||
              warning=="DSH still enforces a larger native minimum size.")warning="";
    }
    void SaveBounds() {
      if(!config.prefs.remember||!Valid()||Win.IsIconic(target)||Win.IsZoomed(target)||!Win.IsWindowVisible(target))return;
      Win.RECT r;if(!ReadRect(out r))return;
      config.bounds=new SavedBounds{x=r.L,y=r.T,width=r.W,height=r.H,dpi=Dpi(),anchor=""};
      Save();
    }
    void SnapMove() {
      if(!Valid()||Win.IsIconic(target)||Win.IsZoomed(target)||!Win.IsWindowVisible(target))return;
      Win.RECT r;if(!ReadRect(out r))return;
      Win.RECT work=Work(r);int dpi=MonitorDpi(r);
      // Only a completed move gesture can enter this path. A resize never
      // computes an anchor, clamps to the work area, or changes position here.
      anchor=Detect(r,work,Px(20,dpi),0,"edge");
      Move(MoveOnlyPlace(r,work,anchor),false);
      SaveBounds();
    }
    void ApplyTopmost() {
      if(!Valid())return;
      if(!Win.SetWindowPos(target,config.prefs.alwaysOnTop?Win.TOPMOST:Win.NOTOPMOST,0,0,0,0,
          Win.SWP_NOMOVE|Win.SWP_NOSIZE|Win.SWP_NOACTIVATE))
        warning="Could not set always-on-top.";
    }
    void RestoreOpacity() {
      if(!Valid())return;
      int ex=Win.GetWindowLong(target,Win.GWL_EXSTYLE);
      bool wasLayered=(originalExStyle&Win.WS_EX_LAYERED)!=0;
      if(wasLayered) {
        if((ex&Win.WS_EX_LAYERED)==0)Win.SetWindowLong(target,Win.GWL_EXSTYLE,ex|Win.WS_EX_LAYERED);
        if(originalLayeredReadable)Win.SetLayeredWindowAttributes(target,originalColorKey,originalAlpha,originalAlphaFlags);
      } else if((ex&Win.WS_EX_LAYERED)!=0) {
        Win.SetWindowLong(target,Win.GWL_EXSTYLE,ex&~Win.WS_EX_LAYERED);
        Win.SetWindowPos(target,IntPtr.Zero,0,0,0,0,Win.SWP_FRAMECHANGED|Win.SWP_NOMOVE|Win.SWP_NOSIZE|Win.SWP_NOZORDER|Win.SWP_NOACTIVATE);
      }
    }
    void ApplyOpacity() {
      if(!Valid())return;
      if(config.prefs.opacity==100){RestoreOpacity();return;}
      if((originalExStyle&Win.WS_EX_LAYERED)!=0&&!originalLayeredReadable) {
        warning="This desktop uses per-pixel transparency; whole-window opacity was left unchanged.";return;
      }
      int ex=Win.GetWindowLong(target,Win.GWL_EXSTYLE);
      if((ex&Win.WS_EX_LAYERED)==0)Win.SetWindowLong(target,Win.GWL_EXSTYLE,ex|Win.WS_EX_LAYERED);
      uint flags=Win.LWA_ALPHA;
      if(originalLayeredReadable)flags|=originalAlphaFlags&1u;
      byte a=(byte)Math.Round(255*config.prefs.opacity/100.0);
      if(!Win.SetLayeredWindowAttributes(target,originalColorKey,a,flags)) {
        RestoreOpacity();warning="This desktop renderer does not accept native opacity.";
      }
    }
    bool RegisterShortcut(int id,string value) {
      uint mods,key;string canonical;
      return ParseShortcut(value,out mods,out key,out canonical)&&Win.RegisterHotKey(IntPtr.Zero,id,mods|Win.MOD_NOREPEAT,key);
    }
    void Hotkey(bool enable) {
      if(hotkeyRegistered)Win.UnregisterHotKey(IntPtr.Zero,HotkeyId);
      if(modeHotkeyRegistered)Win.UnregisterHotKey(IntPtr.Zero,ModeHotkeyId);
      if(rescueHotkeyRegistered)Win.UnregisterHotKey(IntPtr.Zero,RescueHotkeyId);
      hotkeyRegistered=modeHotkeyRegistered=rescueHotkeyRegistered=false;
      if(!enable||capturing)return;
      hotkeyRegistered=RegisterShortcut(HotkeyId,config.prefs.shortcut);
      modeHotkeyRegistered=RegisterShortcut(ModeHotkeyId,config.prefs.modeShortcut);
      rescueHotkeyRegistered=RegisterShortcut(RescueHotkeyId,config.prefs.rescueShortcut);
      if(!hotkeyRegistered||!modeHotkeyRegistered||!rescueHotkeyRegistered)
        warning="One or more shortcuts are unavailable. Change them in plugin settings.";
    }
    void ToggleVisibility() {
      if(!Valid())return;
      gesture="";changed=false;awaitingSettle=false;nativeTracking=false;
      if(!Win.IsWindowVisible(target)||Win.IsIconic(target)) {
        Win.ShowWindow(target,Win.SW_RESTORE);
        if(hasHiddenBounds){Move(Place(hiddenBounds,Work(hiddenBounds),0,"",false),true);hasHiddenBounds=false;}
        ApplyTopmost();ApplyOpacity();Win.SetForegroundWindow(target);
      } else {
        hasHiddenBounds=ReadRect(out hiddenBounds);
        SaveBounds();Win.ShowWindow(target,Win.SW_MINIMIZE);
      }
    }
    void Enter() {
      if(Valid())return;
      if(!layoutReady)throw new InvalidOperationException("Open a Chat session in DSH before entering floating mode.");
      IntPtr h=Discover();
      for(int attempt=0;h==IntPtr.Zero&&attempt<4;attempt++) {
        Thread.Sleep(70);h=Discover();
      }
      if(h==IntPtr.Zero)throw new InvalidOperationException("No verified DSH desktop window. Restore the DSH main window and open a Chat session; if several windows are open, focus the intended one.");
      target=h;targetThread=Win.GetWindowThreadProcessId(target,out targetPid);
      if(!Valid()){target=IntPtr.Zero;targetPid=targetThread=0;throw new InvalidOperationException("DSH window changed during discovery. Retry entering floating mode.");}
      // A cached window can be minimized/hidden. Reopen it before saving
      // its normal placement, so Restore never returns to a hidden state.
      if(!Win.IsWindowVisible(target)||Win.IsIconic(target)) {
        Win.ShowWindow(target,Win.SW_RESTORE);
        if(!Win.IsWindowVisible(target))Win.ShowWindow(target,Win.SW_SHOW);
      }
      originalPlacement=new Win.WINDOWPLACEMENT();originalPlacement.length=Marshal.SizeOf(typeof(Win.WINDOWPLACEMENT));
      if(!Win.GetWindowPlacement(target,ref originalPlacement)) {
        target=IntPtr.Zero;targetPid=targetThread=0;throw new InvalidOperationException("Cannot save the original window placement.");
      }
      RememberWindow(target);
      originalExStyle=Win.GetWindowLong(target,Win.GWL_EXSTYLE);
      originalStyle=Win.GetWindowLong(target,Win.GWL_STYLE);frameChanged=false;
      originalColorKey=0;originalAlpha=255;originalAlphaFlags=0;
      originalLayeredReadable=(originalExStyle&Win.WS_EX_LAYERED)!=0&&
        Win.GetLayeredWindowAttributes(target,out originalColorKey,out originalAlpha,out originalAlphaFlags);
      try {
        Win.RECT initial;if(!ReadRect(out initial))throw new InvalidOperationException("Cannot read window bounds.");
        Win.RECT basis=initial;
        SavedBounds b=config.prefs.remember?config.bounds:null;
        if(b!=null)basis=new Win.RECT(b.x,b.y,b.x+b.width,b.y+b.height);
        Win.RECT work=Work(basis);int dpi=MonitorDpi(basis);
        int w=b==null?Px(360,dpi):Math.Max(Px(300,dpi),(int)Math.Round(b.width*dpi/(double)b.dpi));
        int hh=b==null?Px(420,dpi):Math.Max(Px(300,dpi),(int)Math.Round(b.height*dpi/(double)b.dpi));
        w=Math.Min(w,work.W);hh=Math.Min(hh,work.H);
        anchor="";
        int x=b==null?work.R-w:b.x,y=b==null?work.B-hh:b.y;
        if(Win.IsZoomed(target)||Win.IsIconic(target))Win.ShowWindow(target,Win.SW_RESTORE);
        ChangeFrame(true);
        Move(Place(new Win.RECT(x,y,x+w,y+hh),work,Px(config.prefs.margin,dpi),anchor,false),true);
        Win.RECT actual;
        if(ReadRect(out actual)) {
          if(actual.W>w+4||actual.H>hh+4)warning="The desktop shell enforces a larger minimum window size.";
          Win.RECT aligned=Place(actual,Work(actual),Px(config.prefs.margin,MonitorDpi(actual)),anchor,false);
          if(aligned.L!=actual.L||aligned.T!=actual.T)Move(aligned,false);
        }
        ApplyTopmost();ApplyOpacity();SaveBounds();Win.SetForegroundWindow(target);
      } catch { Restore();throw; }
    }
    void Restore() {
      capturing=false;Hotkey(false);gesture="";changed=false;nativeTracking=false;awaitingSettle=false;
      if(Valid()) {
        try { SaveBounds(); } catch {}
        try { RestoreOpacity(); } catch {}
        try { if(frameChanged)ChangeFrame(false); } catch { warning="Could not restore native frame."; }
        try {
          Win.SetWindowPos(target,(originalExStyle&Win.WS_EX_TOPMOST)!=0?Win.TOPMOST:Win.NOTOPMOST,
            0,0,0,0,Win.SWP_NOMOVE|Win.SWP_NOSIZE|Win.SWP_NOACTIVATE);
          if(!Win.IsWindowVisible(target)||Win.IsIconic(target))Win.ShowWindow(target,Win.SW_RESTORE);
          if(!Win.SetWindowPlacement(target,ref originalPlacement))warning="Original placement could not be fully restored.";
          if(!Win.IsWindowVisible(target)||Win.IsIconic(target))Win.ShowWindow(target,Win.SW_RESTORE);
          if(!Win.IsWindowVisible(target))Win.ShowWindow(target,Win.SW_SHOW);
          Win.SetForegroundWindow(target);
        } catch { warning="Original window placement could not be fully restored."; }
      }
      // End the floating session, but retain rememberedWindow and its process
      // identity for the next entry. A new HWND is revalidated on discovery.
      target=IntPtr.Zero;targetPid=targetThread=0;anchor="";frameChanged=false;hasHiddenBounds=false;
      Hotkey(true);
    }
    bool MouseDown() { return (Win.GetAsyncKeyState(1)&0x8000)!=0; }
    void StartGesture(string edge) {
      if(!Valid())throw new InvalidOperationException("Enter floating mode first.");
      if(edge!="move"&&edge!="n"&&edge!="s"&&edge!="e"&&edge!="w"&&edge!="ne"&&edge!="nw"&&edge!="se"&&edge!="sw")
        throw new InvalidOperationException("Invalid resize handle");
      if(!MouseDown())return;
      if(!ReadRect(out gestureDesired)||!Win.GetCursorPos(out gestureCursor))return;
      gestureMinW=Px(300,Dpi());gestureMinH=Px(300,Dpi());
      gesture=edge;changed=false;nativeTracking=false;awaitingSettle=false;anchor="";
    }
    void FinishResize(Win.RECT desired) {
      // A bounded follow-up handles a delayed Electron size correction. Do
      // not keep fighting the shell if it insists on a minimum.
      Move(desired,true);
      ReportResize(desired);
      settleBounds=desired;settleAt=Environment.TickCount;
      awaitingSettle=true;anchor="";
    }
    void StopGesture() {
      if(gesture=="")return;
      bool resize=gesture!="move";
      gesture="";
      if(changed) {
        if(resize)FinishResize(gestureDesired);
        else SnapMove();
      }
      changed=false;
    }
    void GestureTick() {
      // GetAsyncKeyState is authoritative; pointer capture can be lost as a
      // Chromium window changes geometry. Never stop on a DOM capture event.
      if(!MouseDown()){StopGesture();return;}
      Win.POINT now;if(!Win.GetCursorPos(out now))return;
      int dx=now.X-gestureCursor.X,dy=now.Y-gestureCursor.Y;
      if(dx==0&&dy==0)return;
      gestureCursor=now;
      Win.RECT r=gestureDesired;
      if(gesture=="move") {
        r.L+=dx;r.R+=dx;r.T+=dy;r.B+=dy;
      } else {
        r=ResizeStep(r,gesture,dx,dy,gestureMinW,gestureMinH);
      }
      // At min size an inward movement may not alter geometry at all.
      // Consume the cursor delta anyway so outward reversal is immediate.
      if(Equal(r,gestureDesired))return;
      gestureDesired=r;changed=true;
      Move(r,gesture!="move");
      if(gesture!="move")ReportResize(r);
    }
    void Tick() {
      if(capturing&&unchecked(Environment.TickCount-captureStart)>=15000) {capturing=false;Hotkey(true);}
      Win.MSG m;
      while(Win.PeekMessage(out m,IntPtr.Zero,Win.WM_HOTKEY,Win.WM_HOTKEY,Win.PM_REMOVE)) {
        try {
          if(m.wParam.ToUInt64()==(ulong)HotkeyId)ToggleVisibility();
          else if(m.wParam.ToUInt64()==(ulong)ModeHotkeyId) {
            if(Valid())Restore();else Enter();
          }
          else if(m.wParam.ToUInt64()==(ulong)RescueHotkeyId) {
            if(Valid())Restore();
          }
        } catch(Exception e) { warning=e.Message; }
      }
      if(!Valid()) {
        if(target!=IntPtr.Zero){Hotkey(false);target=IntPtr.Zero;targetPid=targetThread=0;Hotkey(true);}
        return;
      }
      bool down=MouseDown();
      if(Win.IsIconic(target)||Win.IsZoomed(target)||!Win.IsWindowVisible(target)) {
        gesture="";nativeTracking=false;awaitingSettle=false;previousDown=down;return;
      }
      if(gesture!="") { GestureTick();previousDown=down;return; }
      Win.RECT r;
      if(!ReadRect(out r)){previousDown=down;return;}
      // Electron can still hit-test the very outer edge as a native border.
      // Record that gesture only as a fallback; the inset DOM handles are
      // preferred. Do not fight an active native modal resize.
      if(down&&!previousDown) {
        awaitingSettle=false;nativeTracking=false;
        Win.POINT pt;
        if(Win.GetCursorPos(out pt)&&Win.GetAncestor(Win.GetForegroundWindow(),2)==target) {
          nativeEdge=EdgeAt(r,pt,Px(10,Dpi()));
          if(nativeEdge!="") {
            nativeTracking=true;nativeCursor=pt;nativeStart=r;
            nativeMinW=Px(300,Dpi());nativeMinH=Px(300,Dpi());
          }
        }
      }
      if(!down&&previousDown&&nativeTracking) {
        nativeTracking=false;
        if(SizeChanged(nativeStart,r)) {
          Win.POINT now;
          if(Win.GetCursorPos(out now)) {
            // Recover from an unexpected native jump using the original
            // bounds and actual cursor delta, without any magnetic snap.
            settleBounds=ResizeStep(nativeStart,nativeEdge,now.X-nativeCursor.X,now.Y-nativeCursor.Y,nativeMinW,nativeMinH);
            settleAt=Environment.TickCount;awaitingSettle=true;anchor="";
          }
        }
      }
      if(!down&&awaitingSettle&&unchecked(Environment.TickCount-settleAt)>=120) {
        awaitingSettle=false;
        Move(settleBounds,true);ReportResize(settleBounds);SaveBounds();
      }
      previousDown=down;
    }
    Dictionary<string,object> State(object id,bool ok,string error) {
      var r=new Dictionary<string,object>();
      r["id"]=id;r["ok"]=ok;r["mode"]=Valid()?"floating":"normal";
      r["prefs"]=config.prefs;r["anchor"]=anchor;r["warning"]=warning;
      r["hotkeyRegistered"]=hotkeyRegistered;
      r["modeHotkeyRegistered"]=modeHotkeyRegistered;
      r["rescueHotkeyRegistered"]=rescueHotkeyRegistered;
      r["layoutReady"]=layoutReady;r["capturing"]=capturing;
      r["hidden"]=Valid()&&(!Win.IsWindowVisible(target)||Win.IsIconic(target));
      if(error!=null)r["error"]=error;
      Win.RECT rect;
      if(ReadRect(out rect)&&!Win.IsIconic(target))r["bounds"]=new SavedBounds{x=rect.L,y=rect.T,width=rect.W,height=rect.H,dpi=Dpi(),anchor=anchor};
      return r;
    }
    void Handle(string line) {
      object id=null;Dictionary<string,object> reply;
      try {
        if(line.Length>12000)throw new InvalidOperationException("Request too large");
        Dictionary<string,object> d=json.Deserialize<Dictionary<string,object>>(line);
        d.TryGetValue("id",out id);
        string action=Str(d,"action","");
        if(action!="status"&&action!="layout")warning="";
        switch(action) {
          case "status":break;
          case "layout":layoutReady=Bool(d,"ready",false);break;
          case "capture":
            capturing=Bool(d,"active",false);captureStart=Environment.TickCount;Hotkey(!capturing);break;
          case "enter":Enter();break;
          case "restore":Restore();break;
          case "hide":ToggleVisibility();break;
          case "prefs":
            object p;
            if(!d.TryGetValue("prefs",out p)||!(p is Dictionary<string,object>))throw new InvalidOperationException("Invalid preferences");
            if(capturing){capturing=false;Hotkey(true);}
            UpdatePrefs((Dictionary<string,object>)p);
            if(Valid()){ApplyTopmost();ApplyOpacity();}
            break;
          case "defaults":
            capturing=false;
            Preferences oldPrefs=config.prefs;
            config.prefs=new Preferences();Sanitize();Hotkey(true);
            if(!hotkeyRegistered||!modeHotkeyRegistered||!rescueHotkeyRegistered) {
              config.prefs=oldPrefs;Hotkey(true);
              throw new InvalidOperationException("Default shortcuts are unavailable. Previous settings retained.");
            }
            config.bounds=null;Save();
            if(Valid()){ApplyTopmost();ApplyOpacity();}
            break;
          case "drag-start":StartGesture(Str(d,"edge",""));break;
          case "drag-stop":if(!MouseDown())StopGesture();break;
          default:throw new InvalidOperationException("Unknown action");
        }
        reply=State(id,true,null);
      } catch(Exception e) { reply=State(id,false,e.Message); }
      Console.WriteLine(json.Serialize(reply));Console.Out.Flush();
    }
    void ReadInput() {
      try { string s;while((s=Console.ReadLine())!=null)queue.Enqueue(s); }
      catch(IOException) {}
      finally { eof=true; }
    }
    static void Assert(bool condition,string name) {
      if(!condition)throw new Exception("Geometry test failed: "+name);
    }
    public static string SelfTest() {
      Win.RECT work=new Win.RECT(0,0,1920,1040);
      Win.RECT r=new Win.RECT(1501,479,1921,1039);
      Assert(Detect(r,work,20,8,"all")=="bottom-right","corner detection");
      Win.RECT p=Place(r,work,8,"bottom-right",false);
      Assert(p.R==1912&&p.B==1032&&p.W==420&&p.H==560,"bottom-right avoids taskbar");
      Win.RECT r2=new Win.RECT(100,2,520,562);
      Assert(Detect(r2,work,20,8,"all")=="top","top edge");
      Assert(Detect(r2,work,20,8,"corner")=="","corner-only excludes edge");
      Assert(Detect(r,work,20,8,"edge")=="right","edge-only does not combine axes");
      Win.RECT negative=new Win.RECT(-1920,0,0,1040);
      p=Place(new Win.RECT(-800,20,-380,580),negative,8,"top-left",false);
      Assert(p.L==-1912&&p.T==8,"negative-coordinate monitor");
      p=Place(new Win.RECT(1500,500,1900,900),work,8,"right",true);
      Assert(p.R==1912&&p.T==320,"manual edge centering");
      p=Place(new Win.RECT(0,0,800,700),work,8,"bottom-right",false);
      Assert(p.R==1912&&p.B==1032,"resize keeps corner");
      p=Place(new Win.RECT(-10000,-10000,-9580,-9440),work,8,"",false);
      Assert(p.L==0&&p.T==0,"offscreen clamp");
      Assert(Px(20,144)==30,"150 percent scaling");
      uint mods,key;string canonical;
      Assert(ParseShortcut("Ctrl+Alt+K",out mods,out key,out canonical)&&mods==3&&key==0x4B,"custom key");
      Assert(ParseShortcut("Win+Shift+F8",out mods,out key,out canonical)&&canonical=="Shift+Win+F8","canonical key");
      Assert(!ParseShortcut("Shift+A",out mods,out key,out canonical),"typing protection");
      Assert(!ParseShortcut("Ctrl+F12",out mods,out key,out canonical),"reserved F12");
      Assert(!ParseShortcut("Ctrl+Ctrl+A",out mods,out key,out canonical),"duplicate modifiers");
      p=Place(new Win.RECT(1500,480,1920,1040),work,0,"right",false);
      Assert(p.R==1920,"zero margin");
      Win.RECT minRect=new Win.RECT(100,100,400,400);
      Win.RECT q=ResizeStep(minRect,"se",-12,-10,300,300);
      Assert(Equal(q,minRect),"minimum inward movement is a no-op");
      q=ResizeStep(q,"se",1,2,300,300);
      Assert(q.W==301&&q.H==302,"immediate reversal at minimum");
      q=ResizeStep(q,"se",-1,-2,300,300);
      Assert(Equal(q,minRect),"reverse again without dead zone");
      q=ResizeStep(new Win.RECT(100,100,768,859),"se",-2,-3,300,300);
      Assert(q.W==666&&q.H==756,"large native bounds can shrink immediately");
      q=ResizeStep(minRect,"nw",-5,-6,300,300);
      Assert(q.W==305&&q.H==306&&q.R==400&&q.B==400,"northwest keeps opposite corner");
      q=ResizeStep(minRect,"e",1,90,300,300);
      Assert(q.W==301&&q.H==300,"horizontal resize leaves height unchanged");
      q=MoveOnlyPlace(new Win.RECT(0,0,2200,1400),work,"left");
      Assert(q.W==2200&&q.H==1400,"move never changes size");
      q=MoveOnlyPlace(new Win.RECT(1500,470,1919,1030),work,"right");
      Assert(q.R==1920&&q.W==419&&q.H==560,"snap changes position only");
      Assert(EdgeAt(minRect,new Win.POINT{X=399,Y=399},10)=="se","outer-edge fallback");
      IntPtr hwnd=new IntPtr(1234),other=new IntPtr(5678);
      Assert(SameWindowIdentity(hwnd,100,200,300,"Chrome_WidgetWin_1",hwnd,100,200,300,"Chrome_WidgetWin_1"),"cached window remains valid after title change");
      Assert(!SameWindowIdentity(hwnd,100,200,300,"Chrome_WidgetWin_1",hwnd,101,200,300,"Chrome_WidgetWin_1"),"reject different owner");
      Assert(!SameWindowIdentity(hwnd,100,200,300,"Chrome_WidgetWin_1",hwnd,100,201,300,"Chrome_WidgetWin_1"),"reject different thread");
      Assert(!SameWindowIdentity(hwnd,100,200,300,"Chrome_WidgetWin_1",hwnd,100,200,301,"Chrome_WidgetWin_1"),"reject recycled PID");
      Assert(!SameWindowIdentity(hwnd,100,200,300,"Chrome_WidgetWin_1",hwnd,100,200,300,"Notepad"),"reject different class");
      Assert(!SameWindowIdentity(hwnd,100,200,0,"Chrome_WidgetWin_1",hwnd,100,200,0,"Chrome_WidgetWin_1"),"reject unknown process start");
      Assert(!SameWindowIdentity(hwnd,100,200,300,"Chrome_WidgetWin_1",other,100,200,300,"Chrome_WidgetWin_1"),"reject different HWND");
      Assert(SelectCandidate(new List<IntPtr>{hwnd,other},other)==other,"prefer verified foreground");
      Assert(SelectCandidate(new List<IntPtr>{hwnd,other},IntPtr.Zero)==IntPtr.Zero,"reject ambiguous candidates");
      Assert(SelectCandidate(new List<IntPtr>{hwnd},other)==hwnd,"select sole verified candidate");
      return "35 geometry/shortcut/window-identity assertions passed; no native windows were modified.";
    }
    public static void Run(int hostPid,string statePath) {
      try { Win.SetThreadDpiAwarenessContext(new IntPtr(-4)); }
      catch { try{Win.SetProcessDPIAware();}catch{} }
      Controller c=new Controller(hostPid,statePath);
      c.Save();c.Hotkey(true);
      var reader=new Thread(c.ReadInput);reader.IsBackground=true;reader.Start();
      try {
        using(Process host=Process.GetProcessById(hostPid)) {
          int check=Environment.TickCount;
          while(!c.eof) {
            string line;int count=0;
            while(count++<16&&c.queue.TryDequeue(out line))c.Handle(line);
            try{c.Tick();}catch(Exception e){c.warning=e.Message;c.gesture="";c.awaitingSettle=false;}
            if(unchecked(Environment.TickCount-check)>=1000) {
              if(host.HasExited)break;check=Environment.TickCount;
            }
            Thread.Sleep(c.gesture!=""?16:25);
          }
        }
      } finally { c.Restore();c.Hotkey(false); }
    }
  }
}
