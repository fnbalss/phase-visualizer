using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
namespace Phase {
static class Verify {
    public static bool Testing;
    static void Save(Visualizer p,string path,int width,int height){
        var v=new DrawingVisual();using(var d=v.RenderOpen()){p.RenderTo(d,width,height);}
        var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);target.Render(v);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));using(var file=File.Create(path+".png"))enc.Save(file);
    }
    public static unsafe void Run(){
        Testing=true;
        var sb=new StringBuilder();
        try{
            int n=16384;var a=new Analyzer(n);
            float[][] channels={new float[n],new float[n]};
            foreach(int rate in new int[]{44100,48000,96000}){
                foreach(double hz in new double[]{25,31.5,55,80.5,110,440,997,1000,3210.4,10000,19000}){
                    for(int i=0;i<n;i++){
                        channels[0][i]=(float)(Math.Pow(10,-12.0/20)*Math.Sin(2*Math.PI*i*hz/rate));
                        channels[1][i]=-channels[0][i];
                    }
                    var result=a.Analyze(channels,rate);
                    sb.AppendFormat(CultureInfo.InvariantCulture,"{0} Hz @ {1} => {2:F5} Hz {3:F5} dBFS\r\n",hz,rate,result.Hz,result.Level);
                    if(Math.Abs(result.Hz-hz)>.1 || Math.Abs(result.Level+12)>.1)throw new Exception("DSP error");
                }
            }
            var test=new Audio();test.Reset(48000,2);
            float[] frames=new float[n*2];
            for(int i=0;i<n;i++){
                frames[2*i]=(float)(.5*Math.Sin(2*Math.PI*80*i/48000));
                frames[2*i+1]=(float)(.25*Math.Sin(2*Math.PI*1200*i/48000));
            }
            fixed(float* ptr=frames)test.Feed((IntPtr)ptr,n,32,true,false,8);
            var pump=new Thread(test.Compute);pump.IsBackground=true;pump.Start();
            for(int i=0;i<100 && test.Latest==null;i++)Thread.Sleep(10);
            Reading separate=test.Latest;
            if(separate==null || Math.Abs(separate.Hz-80)>.1 || Math.Abs(separate.Level+6.0206)>.05 ||
               Math.Abs(separate.Band(1190,1210)+12.0412)>.05)throw new Exception("Stereo packet");
            test.Feed(IntPtr.Zero,n,32,true,true,8);
            for(int i=0;i<100 && test.Latest==separate;i++)Thread.Sleep(10);
            test.Quit=true;
            if(test.Latest.Hz!=0)throw new Exception("Silent packet");
            sb.AppendLine("Stereo float packets: 80 Hz left, 1200 Hz right, silence OK");
            var p=new Visualizer(null);
            var sig=new float[][]{new float[n]};
            p.sample=a.Analyze(sig,48000);
            if(p.sample.Hz!=0)throw new Exception("Silence");
            Save(p,"silent",1000,625);
            for(int i=0;i<n;i++)sig[0][i]=Audio.Music(10+i/48000.0,0);
            p.sample=a.Analyze(sig,48000);p.audio.Source=2;
            Save(p,"live",1280,790);
            p.Mode=1;p.Photo=1;p.Theme=1;Save(p,"bars",1000,645);
            p.Menu=3;Save(p,"menu",840,540);
            p.Menu=0;p.Mode=2;p.Photo=0;p.Theme=3;
            for(int k=0;k<240;k++){
                for(int i=0;i<n;i++)sig[0][i]=Audio.Music(10+k/30.0+i/48000.0,0);
                p.sample=a.Analyze(sig,48000);p.PushHistory();
            }
            Save(p,"history",1120,686);
            var audio=new Audio();audio.Start();Thread.Sleep(1600);
            sb.AppendLine("WASAPI connected="+audio.Connected+"  "+audio.Rate+" Hz channels="+audio.Channels+" "+audio.Error);
            audio.Source=1;Thread.Sleep(650);
            if(audio.Latest==null || Math.Abs(audio.Latest.Hz-440)>.05)throw new Exception("Tone source");
            sb.AppendLine("Tone source="+audio.Latest.Hz+" Hz");
            audio.Source=0;Thread.Sleep(800);sb.AppendLine("Reconnected="+audio.Connected);audio.Quit=true;
            var app=new Application();
            var window=new App{Opacity=0,ShowInTaskbar=false,ShowActivated=false};
            var view=(Visualizer)window.Content;
            var timer=new System.Windows.Threading.DispatcherTimer();
            timer.Interval=TimeSpan.FromMilliseconds(310);
            int step=0;
            timer.Tick+=delegate{
                step++;
                if(step==1)view.Do("src1");
                if(step==2){view.Do("mode1");view.Do("menu2");}
                if(step==3){view.Do("fft8192");view.Do("mode2");}
                if(step==4){view.Do("pause");view.Do("menu3");}
                if(step==5){view.Do("photo1");view.Do("color1");}
                if(step==6){
                    sb.AppendLine("WPF window "+window.ActualWidth+"x"+window.ActualHeight+", paused="+view.Pause+", mode="+view.Mode+", FFT="+view.audio.Size);
                    timer.Stop();window.Close();
                }
            };
            timer.Start();app.Run(window);
            sb.AppendLine("OK");
        }catch(Exception e){sb.AppendLine(e.ToString());Environment.ExitCode=1;}
        File.WriteAllText("verification.txt",sb.ToString(),Encoding.UTF8);
    }
}
}
