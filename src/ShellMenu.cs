using System;
using System.Reflection;
using Microsoft.Win32;
using System.Runtime.InteropServices;

internal static class ShellMenu
{
    const string Key=@"Software\Classes\SystemFileAssociations\.pdf\shell\PDFtoImgs";
    static readonly string Exe="\""+Assembly.GetExecutingAssembly().Location+"\"";
    static readonly string Command=Exe+" --quick \"%1\"";
    [DllImport("shell32.dll")]
    static extern void SHChangeNotify(int what,uint flags,IntPtr a,IntPtr b);

    public static bool Enabled {
        get {
            using(var cmd=Registry.CurrentUser.OpenSubKey(Key+@"\command"))
                return cmd!=null && string.Equals(cmd.GetValue(null) as string,Command,StringComparison.OrdinalIgnoreCase);
        }
        set {
            if(value) {
                using(var verb=Registry.CurrentUser.CreateSubKey(Key)) {
                    verb.SetValue(null,"PDF 转图片");
                    verb.SetValue("Icon",Exe+",0");
                    verb.SetValue("MultiSelectModel","Single");
                    using(var cmd=verb.CreateSubKey("command")) cmd.SetValue(null,Command);
                }
            } else if(Enabled) Registry.CurrentUser.DeleteSubKeyTree(Key,false);
            SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
        }
    }
}
