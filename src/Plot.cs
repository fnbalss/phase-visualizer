using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Phase {
sealed partial class Visualizer {
    double fmax=20000;
    double X(double f){return l+(r-l)*Math.Log(f/20)/Math.Log(fmax/20);}
    double Freq(double x){return 20*Math.Pow(fmax/20,(x-l)/(r-l));}
    double Y(double db){return t+(b-t)*Math.Max(0,Math.Min(1,-db/96));}
    static string Label(double f){return f<1000?f.ToString("0"): (f/1000).ToString("0.##",ru)+"к";}
    void Plot(){
        fmax=sample==null?20000:sample.MaxHz;
        if(Mode==2 && hist!=null)dc.DrawImage(hist,new Rect(l,t,r-l,b-t));
        Brush grid=Solid(Color.FromArgb(40,169,182,185)),sub=Solid(Color.FromArgb(22,169,182,185));
        int spacing=b-t<225?24:12;
        for(int i=0;i<=96;i+=spacing){
            double y=Y(-i);
            Line(l,y,r,y,grid);
            Txt(Mode==2?(i==0?"0 с":"−"+(i/12.0).ToString("0.#",ru)):(i==0?"0":"−"+i),l-15,y,12,mid,mono,1);
        }
        var ticks=w<1010?new int[]{20,50,100,200,500,1000,2000,5000,10000,20000}:new int[]{20,30,50,80,125,200,315,500,800,1250,2000,3150,5000,8000,12500,20000};
        for(int i=0;i<ticks.Length;i++){
            int f=ticks[i];if(f>fmax)continue;
            double x=X(f);
            Line(x,t,x,b,sub);Line(x,b,x,b+5,dim);
            Txt(Label(f),x,b+19,12.5,mid,mono,.5);
        }
        Txt("Гц",l-15,b+19,12,mid,mono,1);
        if(Mode==2)Scale();
        bool valid=sample!=null && sample.Hz>0;
        if(sample!=null && Mode!=2){
            dc.PushClip(new RectangleGeometry(new Rect(l-1,t-1,r-l+2,b-t+2)));
            if(Mode==0)Curve();else Bars();
            dc.Pop();
        }
        if(!valid && !Pause && (audio.Source==0 || sample==null)){
            bool problem=audio.Source==0 && !audio.Connected && host!=null;
            double x=(l+r)/2,y=(t+b)/2;
            if(Mode!=2 || hist==null){
                Box(x-183,y-46,366,92,Solid(Color.FromArgb(227,17,21,23)),14,new Pen(line,1));
                Txt(problem?"Не удалось подключиться к выходу":"Включите музыку в любом приложении",x,y-15,16,fg,strong,.5);
                Txt(problem?"Повторяем подключение  ·  Демо  →":"Сейчас тихо   ·   Показать демо  →",x,y+15,13,ac,strong,.5);
                Hit(x-170,y-2,340,36,"src2");
            }
        }
        if(Menu==0 && lastDraw-lastMove<2600 && sample!=null && mouse.X>=l && mouse.X<=r && mouse.Y>=t && mouse.Y<=b && Find(mouse)==""){
            double x=mouse.X, f=Freq(x);
            string text;
            if(Mode==2)text=f.ToString("0.0",ru)+" Гц   −"+(8*(mouse.Y-t)/(b-t)).ToString("0.0",ru)+" с";
            else{
                double width=(r-l)/(Mode==0?Math.Ceiling((r-l)/1.25):BarCount());
                int k=(int)Math.Min(Math.Ceiling((r-l)/width)-1,Math.Floor((x-l)/width));
                double lo=Freq(l+k*width),hi=Freq(l+(k+1)*width);
                double db=sample.Band(lo,hi);
                if(Mode==0){
                    int first=(int)Math.Max(Math.Ceiling(20/sample.Step),Math.Round(lo/sample.Step));
                    int last=(int)Math.Min(Math.Floor(fmax/sample.Step),Math.Round(hi/sample.Step));
                    first=Math.Min(first,(int)Math.Floor(fmax/sample.Step));
                    int best=first;
                    for(int i=first+1;i<=last;i++)if(sample.Db[i]>sample.Db[best])best=i;
                    f=best*sample.Step;db=sample.Db[best];
                    if(sample.PeakHz[best]>0 && sample.PeakDb[best]>=db && Math.Abs(X(sample.PeakHz[best])-mouse.X)<5){
                        f=sample.PeakHz[best];db=sample.PeakDb[best];
                    }
                    if(sample.Hz>0 && Math.Abs(X(sample.Hz)-mouse.X)<5){f=sample.Hz;db=sample.Level;}
                    x=X(f);
                }
                text=(Mode==0?f.ToString("0.0",ru):lo.ToString("0.#",ru)+"–"+hi.ToString("0.#",ru))+" Гц    "+(db<=-110?"< −110":db.ToString("0.0",ru))+" дБFS";
                Dot(x,Y(db),4,ac);
            }
            Line(x,t,x,b,Solid(Color.FromArgb(125,222,232,230)));
            double size=text.Length*7.4+26,tx=Math.Min(r-size,Math.Max(l,mouse.X-size*.5)),ty=Math.Max(t+19,mouse.Y-27);
            Box(tx,ty-16,size,32,B("22292B"),7,new Pen(B("48504E"),1));
            Txt(text,tx+size/2,ty,12.5,fg,mono,.5);
        }
    }
    LinearGradientBrush Fill(){
        return new LinearGradientBrush(Tint(155).Color,Tint(5).Color,new Point(0,t),new Point(0,b)){MappingMode=BrushMappingMode.Absolute};
    }
    void Curve(){
        int count=(int)Math.Ceiling((r-l)/1.25);
        double step=(r-l)/count;
        StreamGeometry g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(new Point(l,b),true,false);
            for(int i=0;i<count;i++){
                double x=l+step*i;
                double v=sample.Band(Freq(x),Freq(x+step));
                c.LineTo(new Point(x+step*.5,Y(v)),i>0,false);
            }
            c.LineTo(new Point(r,b),false,false);
        }
        g.Freeze();
        dc.DrawGeometry(Fill(),null,g);
        foreach(int width in new int[]{12,6,2}){
            var pen=new Pen(width==2?ac:Tint(width==12?12:26),width==2?1.75:width){LineJoin=PenLineJoin.Round};
            dc.DrawGeometry(null,pen,g);
        }
        if(sample.Hz>=20 && sample.Level>=-96){
            double x=X(sample.Hz),y=Y(sample.Level);
            Dot(x,y,11,Tint(42));Dot(x,y,5,ac);Dot(x,y,2.5,fg);
        }
    }
    int BarCount(){return (int)Math.Min(240,Math.Max(80,(r-l)/7.4));}
    void Bars(){
        int n=BarCount();double step=(r-l)/n;
        var fill=new LinearGradientBrush(accent,Tint(46).Color,new Point(0,t),new Point(0,b)){MappingMode=BrushMappingMode.Absolute};
        for(int i=0;i<n;i++){
            double x=l+i*step,y=Y(sample.Band(Freq(x),Freq(x+step)));
            Box(x+1,y,step-2,b-y,fill,1.2);if(y<b-2)Box(x+1,y,step-2,2,ac,1);
        }
    }
    WriteableBitmap hist;int[] pixels;long lastRow;
    const int HW=850,HH=240;
    int Heat(double db){
        double k=Math.Min(1,Math.Max(0,(db+96)/96));
        double v=Math.Pow(k,1.37),white=Math.Max(0,(k-.78)/.22);
        int rr=(int)(12*(1-v)+accent.R*v+(255-accent.R)*white);
        int gg=(int)(15*(1-v)+accent.G*v+(255-accent.G)*white);
        int bb=(int)(17*(1-v)+accent.B*v+(255-accent.B)*white);
        return (rr<<16)|(gg<<8)|bb;
    }
    public void PushHistory(){
        if(sample==null)return;
        accent=colors[Theme];long now=time.ElapsedMilliseconds*30/1000;
        int rows=(int)Math.Min(HH,Math.Max(0,now-lastRow));if(host==null)rows=1;
        if(hist==null){
            hist=new WriteableBitmap(HW,HH,96,96,PixelFormats.Bgr32,null);
            pixels=new int[HW*HH];for(int i=0;i<pixels.Length;i++)pixels[i]=0x0c0f11;rows=1;
        }
        if(rows==0)return;
        lastRow=now;
        Array.Copy(pixels,0,pixels,rows*HW,(HH-rows)*HW);
        double f=20,ratio=Math.Pow(sample.MaxHz/20,1.0/HW);
        for(int i=0;i<HW;i++){pixels[i]=Heat(sample.Band(f,f*ratio));f*=ratio;}
        for(int i=1;i<rows;i++)Array.Copy(pixels,0,pixels,i*HW,HW);
        hist.WritePixels(new Int32Rect(0,0,HW,HH),pixels,HW*4,0);
    }
    void Scale(){
        double x=r-154;
        Txt("−96",x-8,t-18,11,mid,mono,1);
        for(int i=0;i<100;i++){
            int c=Heat(-96+i*.96);
            Box(x+i,t-21,1.1,6,Solid(Color.FromRgb((byte)(c>>16),(byte)(c>>8),(byte)c)));
        }
        Txt("0 дБFS",x+108,t-18,11,mid,mono);
    }
}
}

