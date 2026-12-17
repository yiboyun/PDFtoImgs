using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

class WindowTest {
    static Assembly asm;
    static Window Make(params string[] args) {
        var obj=Activator.CreateInstance(asm.GetType("App"),new object[]{args});
        var win=(Window)obj.GetType().GetField("win",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(obj);
        win.WindowStartupLocation=WindowStartupLocation.Manual;
        win.Left=-10000;
        win.ShowInTaskbar=false;
        win.ShowActivated=false;
        win.Show();
        return win;
    }
    static void Capture(Window win,string name) {
        win.UpdateLayout();
        var v=(FrameworkElement)win.Content;
        var bmp=new RenderTargetBitmap((int)win.ActualWidth,(int)win.ActualHeight,96,96,PixelFormats.Pbgra32);
        var background=new DrawingVisual();
        using(var ctx=background.RenderOpen()) ctx.DrawRectangle(win.Background,null,new Rect(0,0,win.ActualWidth,win.ActualHeight));
        bmp.Render(background);
        bmp.Render(v);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create("tests/"+name+".png")) png.Save(stream);
    }
    static void Click(Button b) {b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static async Task Check(Window win) {
        var run=(Button)win.FindName("Run");
        for(int i=0;i<150 && (string)run.Content=="取消转换";i++) await Task.Delay(100);
        string status=((TextBlock)win.FindName("Status")).Text;
        Console.WriteLine(status);
        if(!status.Contains("转换结束") || status.Contains("失败")) throw new Exception(status);
    }
    static async Task Test(string[] args) {
        var main=Make();
        await Task.Delay(200);
        Capture(main,"window");
        main.Close();
        var batch=Make();
        var drop=new DataObject(DataFormats.FileDrop,new string[]{args[0],args[1],args[0]});
        var drag=(DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{drop,DragDropKeyStates.None,DragDropEffects.Copy,batch,new Point(20,20)},null);
        drag.RoutedEvent=DragDrop.PreviewDropEvent;
        batch.RaiseEvent(drag);
        if(((StackPanel)batch.FindName("Rows")).Children.Count!=2) throw new Exception("Drop failed");
        var run=(Button)batch.FindName("Run");
        Click(run);
        Click(run);
        await Task.Delay(500);
        if(!((TextBlock)batch.FindName("Status")).Text.Contains("已取消")) throw new Exception("Cancel");
        Click(run);
        await Check(batch);
        Capture(batch,"batch");
        if(((StackPanel)batch.FindName("Rows")).Children.Count!=0 || run.IsEnabled ||
           !((UIElement)batch.FindName("Empty")).IsVisible || !((Button)batch.FindName("Open")).IsEnabled)
            throw new Exception("Completed queue did not reset");
        drop.SetData(DataFormats.FileDrop,new string[]{args[1]});
        drag.Handled=false;
        batch.RaiseEvent(drag);
        if(!run.IsEnabled || ((StackPanel)batch.FindName("Rows")).Children.Count!=1)
            throw new Exception("Next batch contains stale files");
        Click(run);
        await Check(batch);
        if(!((TextBlock)batch.FindName("Status")).Text.Contains("成功 1 份")) throw new Exception("Stale job");
        batch.Close();
        var customApp=Activator.CreateInstance(asm.GetType("App"),new object[]{new string[]{args[1]}});
        var type=customApp.GetType();
        type.GetField("destination",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(customApp,Path.GetFullPath("tests/output"));
        var customWin=(Window)type.GetField("win",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(customApp);
        ((RadioButton)customWin.FindName("Custom")).IsChecked=true;
        ((ComboBox)customWin.FindName("Format")).SelectedIndex=1;
        ((Slider)customWin.FindName("Level")).Value=1;
        Click((Button)customWin.FindName("Run"));
        await Check(customWin);
        customWin.Close();
        var quick=Make("--quick",args[0]);
        await Task.Delay(300);
        await Check(quick);
        Capture(quick,"quick");
        quick.Close();
        if(args.Length>2 && args[2]=="shell") {
            const string key=@"Software\Classes\SystemFileAssociations\.pdf\shell\PDFtoImgs";
            if(Registry.CurrentUser.OpenSubKey(key)!=null) throw new Exception("Existing shell entry. Skipping");
            var prop=asm.GetType("ShellMenu").GetProperty("Enabled");
            try {
                prop.SetValue(null,true);
                if(!(bool)prop.GetValue(null)) throw new Exception("Shell registration");
                Console.WriteLine(Registry.CurrentUser.OpenSubKey(key+@"\command").GetValue(null));
            } finally {prop.SetValue(null,false);}
            if(Registry.CurrentUser.OpenSubKey(key)!=null) throw new Exception("Shell removal");
            Console.WriteLine("Shell registration and removal OK");
        }
    }
    [STAThread] static int Main(string[] args) {
        asm=Assembly.LoadFrom("PDFtoImgs.exe");
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Startup+=async delegate {
            try {await Test(args);app.Shutdown(0);}
            catch(Exception e) {Console.WriteLine(e);app.Shutdown(1);}
        };
        return app.Run();
    }
}


