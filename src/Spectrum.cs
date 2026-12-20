using System;
using System.Threading;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Phase {
sealed class Reading {
    public double[] Db;
    public double[] PeakHz, PeakDb;
    public double Hz, Level=-200;
    public int Rate,N;
    public double Step { get { return (double)Rate/N; } }
    public double MaxHz { get { return Math.Min(20000,Rate/2.0); } }
    public double Bin(double f) {
        double k=Math.Min(Db.Length-1.00001,Math.Max(0,f/Step));
        int i=(int)k;
        return Db[i]+(k-i)*(Db[i+1]-Db[i]);
    }
    public double Band(double a,double b) {
        int i=Math.Max(1,(int)Math.Ceiling(a/Step)), end=Math.Min(Db.Length-1,(int)(b/Step));
        double v=Math.Max(Bin(a),Bin(b));
        for(;i<=end;i++) if(Db[i]>v)v=Db[i];
        for(int j=Math.Max(1,(int)Math.Round(a/Step));j<=Math.Min(Db.Length-1,(int)Math.Round(b/Step));j++){
            if(PeakHz[j]>=a && PeakHz[j]<=b && PeakDb[j]>v)v=PeakDb[j];
        }
        return v;
    }
}
sealed class Analyzer {
    int n;
    double[] win,cos,sin,re,im,amp;
    int[] rev;
    public Analyzer(int size) {
        n=size; win=new double[n]; cos=new double[n];sin=new double[n];re=new double[n];im=new double[n];amp=new double[n/2+1];rev=new int[n];
        for(int i=0;i<n;i++){
            double a=2*Math.PI*i/n;
            cos[i]=Math.Cos(a);sin[i]=-Math.Sin(a);win[i]=.5-.5*cos[i];rev[i]=(rev[i>>1]>>1)|((i&1)*(n/2));
        }
    }
    void Transform(float[] input) {
        for(int i=0;i<n;i++){int j=rev[i]; re[j]=input[i]*win[i]; im[j]=0;}
        for(int len=2;len<=n;len*=2){
            int half=len/2,skip=n/len;
            for(int b=0;b<n;b+=len){
                for(int i=b,k=0;i<b+half;i++,k+=skip){
                    int j=i+half;
                    double x=re[j]*cos[k]-im[j]*sin[k], y=re[j]*sin[k]+im[j]*cos[k];
                    re[j]=re[i]-x;im[j]=im[i]-y;re[i]+=x;im[i]+=y;
                }
            }
        }
        for(int k=0;k<amp.Length;k++)
            amp[k]=Math.Sqrt(re[k]*re[k]+im[k]*im[k])*((k==0 || k==n/2)?2.0:4.0)/n;
    }
    public Reading Analyze(float[][] signal,int rate){
        var r=new Reading{Db=new double[n/2+1],PeakHz=new double[n/2+1],PeakDb=new double[n/2+1],N=n,Rate=rate};
        double best=0;
        foreach(var ch in signal){
            Transform(ch);
            for(int k=0;k<amp.Length;k++) {
                if(amp[k]>r.Db[k])r.Db[k]=amp[k];
                if(k==0 || k>=n/2-1 || amp[k]<=0 || amp[k]<amp[k-1] || amp[k]<amp[k+1])continue;
                double d=2*(amp[k+1]-amp[k-1])/(amp[k-1]+2*amp[k]+amp[k+1]);
                double f=(k+d)*r.Step;
                if(f<20-0.0001 || f>r.MaxHz+.0001)continue;
                double a=amp[k]*(Math.Abs(d)<1e-7?1:Math.PI*d*(1-d*d)/Math.Sin(Math.PI*d));
                if(a>r.PeakDb[k]){r.PeakHz[k]=f;r.PeakDb[k]=a;}
                if(a>best){best=a;r.Hz=f;}
            }
        }
        for(int i=0;i<r.Db.Length;i++){
            r.Db[i]=20*Math.Log10(Math.Max(1e-10,r.Db[i]));
            if(r.PeakHz[i]>0)r.PeakDb[i]=20*Math.Log10(Math.Max(1e-10,r.PeakDb[i]));
        }
        r.Level=20*Math.Log10(Math.Max(1e-10,best));
        if(r.Level < -110)r.Hz=0;
        return r;
    }
}
sealed class Audio {
    public volatile int Size=16384, Source=0;
    public volatile Reading Latest;
    public volatile bool Quit, Connected;
    public volatile string Device="Подключение к Windows…", Error="";
    public volatile int Rate,Channels;
    readonly object gate=new object();
    const int Cap=131072;
    float[][] ring;
    int pos,version;
    public void Start(){
        var t=new Thread(Loop); t.IsBackground=true;t.SetApartmentState(ApartmentState.MTA);t.Start();
        var a=new Thread(Compute);a.IsBackground=true;a.Start();
    }
    public void Reset(int rate,int channels){
        lock(gate){
            ring=new float[channels][];for(int i=0;i<channels;i++)ring[i]=new float[Cap];
            pos=0; Rate=rate;Channels=channels;version++; Latest=null;
        }
    }
    public unsafe void Feed(IntPtr p,int frames,int bits,bool floating,bool silent,int stride){
        lock(gate){
            byte* ptr=(byte*)p;
            for(int i=0;i<frames;i++){
                for(int c=0;c<ring.Length;c++){
                    float v=0;
                    if(!silent){
                        byte* s=ptr+i*stride+c*(bits/8);
                        if(floating)v=bits==32?*(float*)s:(float)(*(double*)s);
                        else if(bits==16)v=*(short*)s/32768f;
                        else if(bits==24)v=((s[0]<<8)|(s[1]<<16)|(s[2]<<24))/2147483648f;
                        else if(bits==32)v=*(int*)s/2147483648f;
                        else v=(s[0]-128)/128f;
                    }
                    ring[c][pos]=(v>=-16 && v<=16)?v:0;
                }
                pos=(pos+1)&(Cap-1);
            }
            version++;
        }
    }
    void Loop(){
        while(!Quit) {
            try{
                if(Source!=0){Connected=false;Thread.Sleep(60);continue;}
                using(var cap=new Capture(this))cap.Run();
            }catch(Exception e){
                Connected=false;Error=e.Message;Device="Нет подключения";
                Reset(48000,2);
                for(int i=0;i<20 && !Quit && Source==0;i++)Thread.Sleep(100);
            }
        }
    }
    public static float Music(double t,int c){
        double beat=t*2.0,phase=beat-Math.Floor(beat),p=phase*.5;
        int chord=((int)(beat/4))%4;
        double f=chord==0?55:chord==1?43.6535:chord==2?65.4064:48.9994;
        double a=2*Math.PI*t*f;
        double y=.38*Math.Sin(2*Math.PI*(47*p+2.5*(1-Math.Exp(-p*44))))*Math.Exp(-p*12);
        y+=.23*Math.Sin(a)+.12*Math.Sin(a*2.001)*Math.Exp(-p*3);
        for(int j=1;j<=12;j++) y+=.049/j*(Math.Sin(a*4*j)+Math.Sin(a*5.994*j+c*.8)+Math.Sin(a*7.14*j))*Math.Exp(-p*2);
        double s=beat*2-Math.Floor(beat*2);
        y+=.09*Math.Sin(a*(8+((int)(beat*2)%4)*2))*Math.Exp(-s*4);
        double noise=Math.Sin(t*1253197+c*99)*18251.4;
        return (float)(y+(noise-Math.Floor(noise)-.5)*(.095*Math.Exp(-s*9)+.13*Math.Exp(-p*13)*((int)beat%2)));
    }
    internal void Compute(){
        Analyzer a=null;float[][] data=null;int n=0,last=-1,old=-1;
        var sw=Stopwatch.StartNew();
        while(!Quit){
            long start=sw.ElapsedMilliseconds;
            int mode=Source,size=Size,rate=48000;
            bool again=false;
            lock(gate){
                if(mode==0 && (ring==null || (last==version && n==size && old==mode)))again=true;
                else {
                    int count=mode==0?ring.Length:1;
                    if(n!=size || data==null || data.Length!=count){
                        data=new float[count][];for(int c=0;c<count;c++)data[c]=new float[size];
                    }
                    if(mode==0){
                        rate=Rate;last=version;
                        int part=Math.Min(pos,size);
                        for(int c=0;c<count;c++){
                            Array.Copy(ring[c],Cap-(size-part),data[c],0,size-part);
                            Array.Copy(ring[c],pos-part,data[c],size-part,part);
                        }
                    }
                }
            }
            if(again){Thread.Sleep(12);continue;}
            if(n!=size){n=size;a=new Analyzer(n);}
            if(mode!=0){
                double t0=start*.001+10;
                for(int i=0;i<n;i++){
                    double t=t0+i/48000.0;
                    data[0][i]=mode==1?(float)(Math.Pow(10,-12.0/20)*Math.Sin(2*Math.PI*440*t)):Music(t,0);
                }
            }
            old=mode;
            var result=a.Analyze(data,rate);
            if(mode==Source && n==Size)Latest=result;
            Thread.Sleep((int)Math.Max(1,(mode==2?33:24)-(sw.ElapsedMilliseconds-start)));
        }
    }
}
}
