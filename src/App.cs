using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed class App
{
    readonly Window win;
    readonly bool quick;
    readonly List<Job> jobs=new List<Job>();
    readonly Button run,open,clear;
    readonly ComboBox format;
    readonly Slider level;
    readonly ProgressBar progress;
    readonly ScrollViewer settings;
    readonly CheckBox shell;
    readonly RadioButton custom;
    string destination,last;
    CancellationTokenSource cancel;
    bool closing;

    sealed class Job {
        public string File,Output;
        public int Pages;
        public TextBlock State;
        public Button View;
    }

    [STAThread]
    static int Main(string[] args)
    {
        try {
            var app=new Application();
            var ui=new App(args);
            return app.Run(ui.win);
        } catch(Exception e) {
            MessageBox.Show(e.GetBaseException().Message,"PDFtoImgs",MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }

    T Find<T>(string name) where T:class { return (T)win.FindName(name); }
    Button Btn(string name) {return Find<Button>(name);}
    void Status(string text) {
        var label=Find<TextBlock>("Status");
        label.Text=text;
        label.ToolTip=text;
    }

    public App(string[] args)
    {
        var asm=Assembly.GetExecutingAssembly();
        using(var stream=asm.GetManifestResourceStream("Main.xaml")) win=(Window)XamlReader.Load(stream);
        using(var stream=asm.GetManifestResourceStream("app.ico")) {
            var icon=new IconBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            win.Icon=Find<Image>("Logo").Source=icon.Frames.OrderByDescending(f=>f.PixelWidth).First();
        }
        win.Height=Math.Min(win.Height,SystemParameters.WorkArea.Height);
        quick=args.FirstOrDefault()=="--quick";
        settings=Find<ScrollViewer>("Settings");
        progress=Find<ProgressBar>("Progress");
        run=Btn("Run"); open=Btn("Open"); clear=Btn("Clear");
        format=Find<ComboBox>("Format");
        format.ItemsSource=Converter.Formats;
        format.SelectedIndex=0;
        level=Find<Slider>("Level");
        level.ValueChanged+=delegate {ShowQuality();};
        ShowQuality();
        custom=Find<RadioButton>("Custom");
        shell=Find<CheckBox>("Shell");
        if(!quick) {
            try {shell.IsChecked=ShellMenu.Enabled;}
            catch {shell.IsEnabled=false;}
        }
        shell.Click+=delegate {
            try {ShellMenu.Enabled=shell.IsChecked==true; Status(shell.IsChecked==true?"已添加右键菜单":"已移除右键菜单");}
            catch(Exception e) {shell.IsChecked=!shell.IsChecked; MessageBox.Show(win,"无法修改右键菜单\n"+e.Message);}
        };
        Btn("Browse").Click+=delegate {Browse();};
        custom.Click+=delegate {if(destination==null) Browse();};
        Btn("Choose").Click+=delegate {
            var picker=new Microsoft.Win32.OpenFileDialog {Filter="PDF 文档|*.pdf",Multiselect=true};
            if(picker.ShowDialog(win)==true) Add(picker.FileNames);
        };
        clear.Click+=delegate {jobs.Clear(); Find<StackPanel>("Rows").Children.Clear(); Refresh();};
        open.Click+=delegate {Open(last);};
        run.Click+=delegate {
            if(cancel!=null) Stop();
            else if(quick) win.Close();
            else Start();
        };
        win.PreviewDragOver+=(s,e)=>{
            e.Effects=cancel==null && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy:DragDropEffects.None;
            e.Handled=true;
        };
        win.PreviewDrop+=(s,e)=>{
            if(cancel==null && e.Data.GetDataPresent(DataFormats.FileDrop))
                Add((string[])e.Data.GetData(DataFormats.FileDrop));
            e.Handled=true;
        };
        win.Closing+=(s,e)=>{if(cancel!=null){e.Cancel=true;closing=true;Stop();}};
        Add(args.Skip(quick?1:0));
        if(quick) {
            win.MinWidth=390; win.Width=460; win.MinHeight=180; win.Height=190;
            win.Title="PDFtoImgs  ·  快速转换";
            win.AllowDrop=false;
            settings.Visibility=Visibility.Collapsed;
            win.ContentRendered+=QuickStart;
        }
    }

    void QuickStart(object sender,EventArgs args) {
        win.ContentRendered-=QuickStart;
        if(jobs.Count>0) Start();
        else {Status("未找到有效的 PDF 文件");run.Content="关闭";run.IsEnabled=true;}
    }

    void ShowQuality() {
        Find<TextBlock>("Quality").Text=level.Value+"  ·  "+Converter.Dpis[(int)level.Value-1]+" DPI";
    }

    void Browse() {
        using(var picker=new System.Windows.Forms.FolderBrowserDialog()) {
            picker.Description="选择输出目录，每份 PDF 将创建独立文件夹";
            picker.SelectedPath=destination??Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK) {
                destination=picker.SelectedPath;
                var folder=Find<TextBlock>("Folder");
                folder.Text=destination;folder.ToolTip=destination;
                custom.IsChecked=true;
            } else if(destination==null) Find<RadioButton>("DefaultDir").IsChecked=true;
        }
    }

    void UpdateQueue() {
        bool any=jobs.Count!=0;
        clear.Visibility=any?Visibility.Visible:Visibility.Collapsed;
        Find<StackPanel>("Empty").Visibility=any?Visibility.Collapsed:Visibility.Visible;
        run.IsEnabled=any;
    }

    void Refresh() {
        UpdateQueue();
        bool any=jobs.Count!=0;
        progress.Value=0;
        Status(any?"已添加 "+jobs.Count+" 份 PDF":"等待添加 PDF 文件");
    }

    void Add(IEnumerable<string> paths) {
        int ignored=0;
        foreach(string path in paths) {
            if(!File.Exists(path) || !path.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)) {ignored++;continue;}
            string file=Path.GetFullPath(path);
            if(jobs.Any(j=>string.Equals(j.File,file,StringComparison.OrdinalIgnoreCase))) continue;
            var row=new DockPanel {Margin=new Thickness(8,5,8,5)};
            var job=new Job {File=file,State=new TextBlock {Text="等待中",VerticalAlignment=VerticalAlignment.Center,
                Foreground=Brushes.SlateGray,Margin=new Thickness(8,0,8,0)}};
            var remove=new Button {Content="×",ToolTip="移除",Padding=new Thickness(9,3,9,3)};
            job.View=new Button {Content="打开",Padding=new Thickness(7,3,7,3),Visibility=Visibility.Collapsed};
            var rows=Find<StackPanel>("Rows");
            remove.Click+=delegate {jobs.Remove(job);rows.Children.Remove(row);Refresh();};
            job.View.Click+=delegate {Open(job.Output);};
            foreach(UIElement item in new UIElement[]{remove,job.State,job.View}) {
                DockPanel.SetDock(item,Dock.Right);row.Children.Add(item);
            }
            row.Children.Add(new TextBlock {Text=Path.GetFileName(file),ToolTip=file,VerticalAlignment=VerticalAlignment.Center,
                TextTrimming=TextTrimming.CharacterEllipsis});
            jobs.Add(job); rows.Children.Add(row);
        }
        Refresh();
        if(ignored>0) Status("已添加 "+jobs.Count+" 份 PDF，忽略 "+ignored+" 个无效项目");
    }

    void Open(string path) {
        try {
            if(!Directory.Exists(path)) throw new DirectoryNotFoundException("文件夹已被移动或删除");
            Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        } catch(Exception e) {MessageBox.Show(win,e.Message,"无法打开目录");}
    }

    void Stop() {
        cancel.Cancel();
        run.IsEnabled=false;
        Status("正在取消，保留已完成的图片…");
    }

    async void Start() {
        if(cancel!=null || jobs.Count==0) return;
        if(custom.IsChecked==true && destination==null) {Browse();return;}
        string root=custom.IsChecked==true?destination:null;
        int dpi=Converter.Dpis[(int)level.Value-1];
        string ext=(string)format.SelectedItem;
        cancel=new CancellationTokenSource();
        var token=cancel.Token;
        settings.IsEnabled=false;
        run.Content="取消转换";
        open.IsEnabled=false;
        last=null;
        progress.Value=0;
        int failed=0,pages=0;
        var completed=new List<int>();
        var errors=new List<string>();
        foreach(var job in jobs) {
            job.State.Text="等待中";job.State.ToolTip=null;
            job.View.Visibility=Visibility.Collapsed;
        }
        for(int i=0;i<jobs.Count && !token.IsCancellationRequested;i++) {
            var job=jobs[i];
            string name=Path.GetFileName(job.File);
            Status("正在读取 "+name);
            job.State.Text="读取中";
            job.State.BringIntoView();
            try {
                await Task.Run(()=>Converter.Convert(job.File,root,dpi,ext,token,(dir,page,total)=>{
                    win.Dispatcher.Invoke(()=>{
                        job.Output=dir;
                        job.Pages=total;
                        job.State.Text=page+" / "+total+" 页";
                        progress.Value=100.0*(i+(double)page/total)/jobs.Count;
                        if(page>0) {
                            pages++;
                            last=dir;
                            job.View.Visibility=Visibility.Visible;
                        }
                        if(!token.IsCancellationRequested)
                            Status("["+ (i+1)+"/"+jobs.Count+"]  "+job.State.Text+"  ·  "+name);
                    });
                }));
                completed.Add(i);
                job.State.Text="完成 "+job.Pages+" 页";
            } catch(OperationCanceledException) {job.State.Text="已取消";break;}
            catch(Exception e) {
                if(token.IsCancellationRequested) {job.State.Text="已取消";break;}
                failed++;
                string reason=e.Message;
                if(e.HResult==unchecked((int)0x8007052B)) reason="需要密码，请先解密 PDF";
                if(e.HResult==unchecked((int)0x80048014)) reason="无法读取文件，PDF 可能已损坏或格式无效";
                job.State.Text="失败"; job.State.ToolTip=reason;
                errors.Add(name+"  ·  "+reason);
                progress.Value=100.0*(i+1)/jobs.Count;
            }
        }
        bool stopped=token.IsCancellationRequested;
        cancel.Dispose();cancel=null;
        settings.IsEnabled=true;
        run.IsEnabled=true;
        run.Content=quick?"关闭":"开始转换";
        open.IsEnabled=last!=null;
        if(last!=null && jobs.Count>1) {
            last=Path.GetDirectoryName(last);
            open.Content="打开最近输出目录";
        } else open.Content="打开输出目录";
        open.ToolTip=last;
        if(!quick) {
            var rows=Find<StackPanel>("Rows").Children;
            for(int n=completed.Count-1;n>=0;n--) {
                jobs.RemoveAt(completed[n]);
                rows.RemoveAt(completed[n]);
            }
            UpdateQueue();
        }
        Status((stopped?"已取消":"转换结束")+"  ·  成功 "+completed.Count+" 份，生成 "+pages+" 张图片"+(failed>0?"，失败 "+failed+" 份":""));
        if(closing) win.Close();
        else if(errors.Count>0) MessageBox.Show(win,string.Join("\n",errors.Take(6))+
            "\n\n请检查 PDF 是否损坏、受密码保护，以及目录是否可写。","部分文件未能转换",MessageBoxButton.OK,MessageBoxImage.Warning);
    }
}


