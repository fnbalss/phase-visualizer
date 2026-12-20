using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;
namespace Phase {
sealed partial class Visualizer {
    BitmapSource art;int artKey=-1;
    double glow;
    void Backdrop(bool hide){
        if(Photo==2)return;
        int key=Theme*10+Photo;
        if(artKey!=key){
            var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(Photo==0?"Portrait":"Tokyo");
            var src=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);stream.Close();
            var f=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
            int iw=f.PixelWidth,ih=f.PixelHeight;byte[] inp=new byte[iw*ih*4];f.CopyPixels(inp,iw*4,0);
            const int s=900;byte[] pix=new byte[s*s*4];var random=new Random(89);
            for(int j=0;j<s;j++)for(int i=0;i<s;i++){
                double u=(i+.5)/s,v=(j+.5)/s;
                double xx=Photo==0?12+u*220:44+u*192,yy=Photo==0?12+v*220:7+v*192;
                int px=(int)xx,py=(int)yy;
                if(px<0 || py<0 || px>=iw-1 || py>=ih-1)continue;
                double lum=0;
                for(int q=0;q<4;q++){
                    int offset=((py+q/2)*iw+px+q%2)*4;
                    lum+=((q%2==0?1-(xx-px):xx-px)*(q<2?1-(yy-py):yy-py))*(inp[offset]*.10+inp[offset+1]*.61+inp[offset+2]*.29)/255;
                }
                double edge=Math.Pow((u-.5)*2,2)+Math.Pow((v-.43)*1.84,2);
                double fade=Math.Min(1,Math.Max(0,(1-edge)*1.95))*Math.Min(1,v*13)*Math.Min(1,(1-v)*6);
                double k=Math.Min(1,Math.Max(0,(lum-.17)*1.30));
                double print=(Math.Sin((i+j)*.65)+Math.Sin((i-j)*.65))*.074;
                double amount=Math.Max(0,Math.Min(1,k+print+(random.NextDouble()-.5)*.143));
                int p=(j*s+i)*4;
                pix[p]=(byte)(17+amount*(accent.B*.75+35));pix[p+1]=(byte)(15+amount*(accent.G*.75+35));pix[p+2]=(byte)(12+amount*(accent.R*.75+35));
                pix[p+3]=(byte)(fade*255);
            }
            art=BitmapSource.Create(s,s,96,96,PixelFormats.Bgra32,null,pix,s*4);art.Freeze();artKey=key;
        }
        double side=Math.Min(w*.56,h*.96),cx=w*.753,top=(hide?0:60)-side*(Photo==0?.092:.025);
        double energy=sample==null?0:Math.Min(1,Math.Max(0,(sample.Band(30,140)+48)/42));
        if(!Pause)glow+=(energy-glow)*(energy>glow?.55:.12);
        double alpha=new double[]{.16,.29,.45,.64,.80}[Light]*(1+.24*glow);
        dc.PushOpacity(alpha);
        var mask=new LinearGradientBrush(Colors.White,Colors.Transparent,new Point(0,Math.Max(60,t*.74)),new Point(0,b)){MappingMode=BrushMappingMode.Absolute};
        dc.PushOpacityMask(mask);
        dc.DrawImage(art,new Rect(cx-side*.5,top,side,side));
        dc.Pop();dc.Pop();
    }
    void Option(double x,double y,double ww,string title,string id,bool active,string right=""){
        if(Over(x,y-18,ww,36) || active)Box(x,y-18,ww,36,active?Tint(22):hot,7);
        Txt(title,x+13,y-1,13.5,active?ac:fg,strong,0,ww-38);
        if(active)Icon("\uE73E",x+ww-17,y,ac,12);
        if(right!="")Txt(right,x+ww-35,y,12,mid,mono,1);
        Hit(x,y-18,ww,36,id);
    }
    void Popup(double margin){
        double ww=Menu==1?356:Menu==2?320:334,hh=Menu==1?207:Menu==2?276:326;
        double x=Menu==1?margin+145:Menu==2?w-margin-ww-117:w-margin-ww,y=Menu==1?59:h-71-hh;
        hits.Clear();Hit(x,y,ww,hh,"blank");
        Box(x-4,y-2,ww+8,hh+10,Solid(Color.FromArgb(80,0,0,0)),17);Box(x,y,ww,hh,B("191E20"),14,new Pen(B("363E3F"),1));
        x+=12;ww-=24;
        if(Menu==1){
            Txt("ИСТОЧНИК СИГНАЛА",x+12,y+23,11,mid,strong);
            Option(x,y+59,ww,"Системный звук Windows","src0",audio.Source==0);
            Option(x,y+99,ww,"Тест 440 Гц  ·  −12 дБFS","src1",audio.Source==1,"T");
            Option(x,y+139,ww,"Музыкальный демосигнал","src2",audio.Source==2,"D");
            Txt("Тест и демо работают без вывода звука.",x+12,y+179,12,mid);
        }else if(Menu==2){
            int rate=sample!=null?sample.Rate:48000;
            Txt("ОКНО ХАННА",x+12,y+23,11,mid,strong);
            Txt("Шаг / длительность",x+ww-16,y+23,11,mid,strong,1);
            for(int i=0;i<5;i++){
                int n=4096<<i;
                Option(x,y+58+39*i,ww,n.ToString("N0",ru),"fft"+n,audio.Size==n,(rate/(double)n).ToString("0.00",ru)+" Гц  / "+(1000.0*n/rate).ToString("0",ru)+" мс");
            }
            Txt("Больше окно — точнее бас, медленнее отклик.",x+11,y+249,12,mid);
        }else{
            Txt("ФОН",x+12,y+24,11,mid,strong);
            for(int i=0;i<3;i++)Option(x,y+57+i*38,ww,photos[i],"photo"+i,Photo==i);
            Txt("ЯРКОСТЬ ФОТО",x+12,y+171,11,mid,strong);
            double st=(ww-18)/5;
            for(int i=0;i<5;i++){
                double xx=x+10+i*st;
                Box(xx,y+190,st-6,8,i<=Light && Photo!=2?ac:B("394042"),4);Hit(xx-2,y+180,st,28,"light"+i);
            }
            Txt("ЦВЕТ",x+12,y+228,11,mid,strong);
            for(int i=0;i<4;i++){
                double xx=x+25+i*40;
                if(i==Theme)dc.DrawEllipse(null,new Pen(fg,1.4),new Point(xx,y+260),15,15);
                Dot(xx,y+260,11,Solid(colors[i]));Hit(xx-18,y+242,36,36,"color"+i);
            }
            Txt(names[Theme],x+ww-15,y+260,14,ac,strong,1);
            Txt(Photo==1?"Фото © Danny Choo  /  CC BY-SA 2.0":"Билли Херрингтон  /  PHASE",x+12,y+301,12,dim);
        }
    }
}
}
