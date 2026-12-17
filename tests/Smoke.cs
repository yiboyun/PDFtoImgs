using System;
using System.Threading;
using System.IO;
class Smoke {
    static void Main(string[] args) {
        try {
            bool rejected=false;
            try {
                Converter.Convert(Path.GetFullPath("tests/invalid.pdf"),args[1],300,"JPG",CancellationToken.None,
                    (d,p,t)=>{}).GetAwaiter().GetResult();
            } catch(Exception e) {
                rejected=true;
                Console.WriteLine("Invalid PDF rejected: "+e.Message);
            }
            if (!rejected) throw new Exception("Invalid PDF accepted");
            foreach(string format in Converter.Formats)
            foreach(int dpi in Converter.Dpis) {
                if (format!="JPG" && dpi!=300) continue;
                Converter.Convert(Path.GetFullPath(args[0]),args[1],dpi,format,CancellationToken.None,
                    (dir,page,total)=>{if(page!=total) return;
                        using(var image=System.Drawing.Image.FromFile(Path.Combine(dir,"0001."+format.ToLowerInvariant()))) {
                            if (image.Width!=Math.Round(595.276*dpi/72) || image.Height!=Math.Round(841.89*dpi/72))
                                throw new Exception("Unexpected page size");
                            Console.WriteLine(format+" "+dpi+" "+image.Width+" x "+image.Height);
                        }}).GetAwaiter().GetResult();
            }
        } catch(Exception e) {Console.WriteLine(e); Environment.ExitCode=1;}
    }
}

