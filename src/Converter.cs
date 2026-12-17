using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Foundation;
using Windows.Storage.Streams;
using System.Runtime.InteropServices;

internal static class Converter
{
    public static readonly int[] Dpis = {72,96,120,144,168,192,216,240,270,300};
    public static readonly string[] Formats = {"JPG","PNG","BMP","TIFF"};

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateDirectory(string path, IntPtr security);

    static string Reserve(string root, string file)
    {
        Directory.CreateDirectory(root);
        string name = Path.GetFileNameWithoutExtension(file).TrimEnd(' ','.');
        if (name.Length == 0) name = "PDF";
        for (int n=1; ; n++) {
            string dir = Path.Combine(root, n==1 ? name : name+" ("+n+")");
            if (CreateDirectory(dir, IntPtr.Zero)) return dir;
            int error = Marshal.GetLastWin32Error();
            if (error!=183 && error!=80) throw new IOException(dir+" — "+new System.ComponentModel.Win32Exception(error).Message);
        }
    }

    static BitmapEncoder Encoder(string format)
    {
        switch(format) {
            case "JPG": return new JpegBitmapEncoder {QualityLevel=95};
            case "PNG": return new PngBitmapEncoder();
            case "BMP": return new BmpBitmapEncoder();
            case "TIFF": return new TiffBitmapEncoder {Compression=TiffCompressOption.Zip};
            default: throw new ArgumentException("未知格式");
        }
    }

    // The inbox compiler references split WinMetadata files. Bridge their callbacks directly.
    static async Task<T> Wait<T>(IAsyncOperation<T> op,CancellationToken token)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        op.Completed = (o,status) => done.TrySetResult(true);
        using(token.Register(op.Cancel)) await done.Task;
        token.ThrowIfCancellationRequested();
        return op.GetResults();
    }

    static async Task Wait(IAsyncAction op,CancellationToken token)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        op.Completed = (o,status) => done.TrySetResult(true);
        using(token.Register(op.Cancel)) await done.Task;
        token.ThrowIfCancellationRequested();
        op.GetResults();
    }

    public static async Task Convert(string file,string root,int dpi,string format,
        CancellationToken token,Action<string,int,int> report)
    {
        var input = await Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(file),token);
        using (var source = await Wait(input.OpenReadAsync(),token)) {
            var doc = await Wait(PdfDocument.LoadFromStreamAsync(source),token);
            int count = (int)doc.PageCount;
            if (count==0) throw new IOException("文档没有页面");
            token.ThrowIfCancellationRequested();
            string dir = Reserve(root ?? Path.GetDirectoryName(file),file);
            report(dir,0,count);
            for (int i=0;i<count;i++) {
                token.ThrowIfCancellationRequested();
                using (var page=doc.GetPage((uint)i))
                using (var buffer=new InMemoryRandomAccessStream()) {
                    uint w = Math.Max(1u,(uint)Math.Round(page.Size.Width*dpi/96.0));
                    uint h = Math.Max(1u,(uint)Math.Round(page.Size.Height*dpi/96.0));
                    if ((long)w*h>100000000) throw new IOException("页面过大，请降低清晰度");
                    var options=new PdfPageRenderOptions {DestinationWidth=w,DestinationHeight=h};
                    await Wait(page.RenderToStreamAsync(buffer,options),token);
                    token.ThrowIfCancellationRequested();
                    buffer.Seek(0);
                    byte[] bytes=new byte[buffer.Size];
                    using(var reader=new DataReader(buffer)) {
                        await Wait(reader.LoadAsync((uint)bytes.Length),token);
                        reader.ReadBytes(bytes);
                    }
                    using (var stream=new MemoryStream(bytes))
                        Save(stream,dir,i+1,dpi,format,token);
                }
                report(dir,i+1,count);
            }
        }
    }

    static void Save(Stream stream,string dir,int index,int dpi,string format,CancellationToken token)
    {
        var frame=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        var rgb=new FormatConvertedBitmap(frame,System.Windows.Media.PixelFormats.Bgr24,null,0);
        int stride=rgb.PixelWidth*3;
        byte[] pixels=new byte[stride*rgb.PixelHeight];
        rgb.CopyPixels(pixels,stride,0);
        var image=BitmapSource.Create(rgb.PixelWidth,rgb.PixelHeight,dpi,dpi,rgb.Format,null,pixels,stride);
        var encoder=Encoder(format);
        encoder.Frames.Add(BitmapFrame.Create(image));
        string path=Path.Combine(dir,index.ToString("D4")+"."+format.ToLowerInvariant());
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)) {
            try { encoder.Save(output); }
            catch { output.Dispose(); File.Delete(tmp); throw; }
        }
        try { token.ThrowIfCancellationRequested(); File.Move(tmp,path); }
        finally { File.Delete(tmp); }
    }
}
