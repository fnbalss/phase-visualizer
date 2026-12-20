using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Phase {
sealed partial class Visualizer:FrameworkElement {
    public readonly Audio audio=new Audio();
    public int Menu,Theme,Photo,Mode,Light=2;
    public bool FocusMode,Pause;
    App host;
    public Reading sample;
    readonly Stopwatch time=Stopwatch.StartNew();
    long lastMove,lastDraw;
    Point mouse=new Point(-10,-10);
    List<KeyValuePair<Rect,string>> hits=new List<KeyValuePair<Rect,string>>();
    DispatcherTimer timer=new DispatcherTimer();
    double w,h,l,r,t,b;
    DrawingContext dc;
    Color[] colors={Hex("C0FC60"),Hex("64E5FF"),Hex("FFA465"),Hex("DE9AFF")};
    Color accent;
    Brush ac,fg=B("F4F5F1"),mid=B("A3AAA8"),dim=B("858E8C"),line=B("282D2F"),panel=B("161A1C"),hot=B("282E30"),bg=B("0C0F11");
    string[] names={"Цитрус","Лёд","Янтарь","Сирень"};
    string[] photos={"Портрет","Токио","Без фото"};
    static Color Hex(string s){return Color.FromRgb(Convert.ToByte(s.Substring(0,2),16),Convert.ToByte(s.Substring(2,2),16),Convert.ToByte(s.Substring(4,2),16));}
    static SolidColorBrush Solid(Color c){var br=new SolidColorBrush(c);br.Freeze();return br;}
    static Brush B(string s){return Solid(Hex(s));}
    SolidColorBrush Tint(int a){return Solid(Color.FromArgb((byte)a,accent.R,accent.G,accent.B));}
    string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhaseSpectrum","settings.txt");
    public Visualizer(App window){
        host=window;FocusVisualStyle=null;ClipToBounds=true;
        MouseMove+=delegate(object s,MouseEventArgs e){mouse=e.GetPosition(this);Wake();};
        MouseLeave+=delegate{mouse=new Point(-1,-1);InvalidateVisual();};
        MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
            mouse=e.GetPosition(this);string key=Find(mouse);Wake();
            if(key!=""){Do(key);return;}
            if(Menu!=0){Menu=0;return;}
            if(FocusMode){FocusMode=false;return;}
            if(mouse.Y<=66 && !host.Full){
                if(e.ClickCount==2)host.Maximize();else if(e.LeftButton==MouseButtonState.Pressed)host.DragMove();
            }else if(e.ClickCount==2)host.ToggleFull();
        };
        MouseRightButtonDown+=delegate{Menu=0;FocusMode=false;Wake();};
    }
    public void Go(){
        try{
            string[] s=File.ReadAllLines(settings);
            int p=int.Parse(s[0]),c=int.Parse(s[1]),m=int.Parse(s[2]),a=int.Parse(s[3]),n=int.Parse(s[4]);
            if(p>=0 && p<3 && c>=0 && c<4 && m>=0 && m<3 && a>=0 && a<5 && n>=4096 && n<=65536 && (n&(n-1))==0){
                Photo=p;Theme=c;Mode=m;Light=a;audio.Size=n;
            }
        }catch{}
        audio.Start();timer.Interval=TimeSpan.FromMilliseconds(25);timer.Tick+=delegate{
            if(host.WindowState==WindowState.Minimized)return;
            bool redraw=sample!=audio.Latest && !Pause;
            if(!Pause)sample=audio.Latest;
            if(Mode==2 && !Pause)PushHistory();
            if(redraw || time.ElapsedMilliseconds-lastDraw>=100 || (Mode==2 && !Pause))InvalidateVisual();
        };timer.Start();
    }
    public void Stop(){
        timer.Stop();audio.Quit=true;
        if(Verify.Testing)return;
        try{Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllLines(settings,new string[]{Photo.ToString(),Theme.ToString(),Mode.ToString(),Light.ToString(),audio.Size.ToString()});}catch{}
    }
    public void Wake(){lastMove=time.ElapsedMilliseconds;InvalidateVisual();}
    string Find(Point p){for(int i=hits.Count-1;i>=0;i--)if(hits[i].Key.Contains(p))return hits[i].Value;return "";}
    public void Do(string id){
        int prev=Menu;Menu=0;
        if(id=="blank"){Menu=prev;return;}
        if(id.StartsWith("menu")){int k=int.Parse(id.Substring(4));Menu=k==prev?0:k;}
        if(id.StartsWith("mode")){Mode=int.Parse(id.Substring(4));hist=null;}
        if(id.StartsWith("src")){
            audio.Source=int.Parse(id.Substring(3));audio.Latest=sample=null;Pause=false;hist=null;
        }
        if(id.StartsWith("fft")){audio.Size=int.Parse(id.Substring(3));Pause=false;hist=null;}
        if(id.StartsWith("photo")){Photo=int.Parse(id.Substring(5));Menu=prev;}
        if(id.StartsWith("color")){Theme=int.Parse(id.Substring(5));Menu=prev;hist=null;}
        if(id.StartsWith("light")){Light=int.Parse(id.Substring(5));Menu=prev;}
        if(id=="pause"){Pause=!Pause;lastRow=time.ElapsedMilliseconds*30/1000;}
        if(id=="hide")FocusMode=!FocusMode;
        if(id=="full")host.ToggleFull();
        if(id=="max")host.Maximize();
        if(id=="min")host.WindowState=WindowState.Minimized;
        if(id=="close")host.Close();
        Wake();
    }
    void Box(double x,double y,double width,double height,Brush fill,double round=0,Pen edge=null){
        if(width>0 && height>0)dc.DrawRoundedRectangle(fill,edge,new Rect(x,y,width,height),round,round);
    }
    void Line(double x,double y,double u,double v,Brush br,double thick=1){dc.DrawLine(new Pen(br,thick),new Point(x,y),new Point(u,v));}
    void Dot(double x,double y,double radius,Brush br){dc.DrawEllipse(br,null,new Point(x,y),radius,radius);}
    void Hit(double x,double y,double width,double height,string key){hits.Add(new KeyValuePair<Rect,string>(new Rect(x,y,width,height),key));}
    bool Over(double x,double y,double width,double height){return mouse.X>=x && mouse.Y>=y && mouse.X<=x+width && mouse.Y<=y+height;}
    static readonly Typeface normal=new Typeface("Segoe UI"),strong=new Typeface("Segoe UI Semibold"),mono=new Typeface("Consolas"),digits=new Typeface("Bahnschrift"),symbol=new Typeface("Segoe MDL2 Assets"),heavy=new Typeface("Segoe UI Bold");
    static readonly CultureInfo ru=CultureInfo.GetCultureInfo("ru-RU");
    double Txt(string text,double x,double center,double size,Brush fill,Typeface font=null,double align=0,double max=0){
        var f=new FormattedText(text,ru,FlowDirection.LeftToRight,font??normal,size,fill,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if(max>0){f.MaxTextWidth=max;f.MaxLineCount=1;f.Trimming=TextTrimming.CharacterEllipsis;}
        dc.DrawText(f,new Point(x-f.Width*align,center-f.Height*.5));return f.Width;
    }
    void Icon(string glyph,double x,double y,Brush color,double size=16){Txt(glyph,x,y,size,color,symbol,.5);}
    void Button(double x,double y,string glyph,string id,string tip,bool selected=false){
        bool hover=Over(x-18,y-18,36,36) && Menu==0;
        if(hover || selected)Box(x-18,y-18,36,36,id=="close"?B("B73445"):selected?Tint(27):hot,8);
        Icon(glyph,x,y,selected?ac:hover?fg:mid,15);Hit(x-18,y-18,36,36,id);
        if(hover){hint=tip;hintX=x;hintY=y;}
    }
    string hint;double hintX,hintY;
    public void RenderTo(DrawingContext drawing,double width,double height){
        w=width;h=height;dc=drawing;lastDraw=time.ElapsedMilliseconds;
        hits.Clear();hint=null;accent=colors[Theme];ac=Solid(accent);
        Box(0,0,w,h,bg);if(w<500 || h<300)return;
        bool hide=FocusMode || (host!=null && host.Full && Menu==0 && lastDraw-lastMove>2600);
        double margin=w>=1100?46:30;
        l=margin+40;r=w-margin;t=Math.Round(Math.Min(255,h*.312));b=h-(hide?58:116);
        if(hide)t=Math.Max(140,t-48);
        Backdrop(hide);
        if(!hide)Header(margin);
        Numbers(hide,margin);
        Plot();
        if(!hide)Footer(margin);
        if(Menu!=0)Popup(margin);
        if(hint!=null && Menu==0){
            double widthTip=hint.Length*7.2+26,tx=Math.Max(10,Math.Min(w-widthTip-10,hintX-widthTip/2)),ty=hintY<80?hintY+41:hintY-42;
            Box(tx,ty-15,widthTip,30,hot,6);Txt(hint,tx+widthTip/2,ty,12,fg,normal,.5);
        }
        if(host!=null)Cursor=hide && lastDraw-lastMove>2600?Cursors.None:Find(mouse)!=""?Cursors.Hand:Cursors.Arrow;
    }
    protected override void OnRender(DrawingContext d){RenderTo(d,ActualWidth,ActualHeight);}
    void Header(double x){
        double y=34;
        Box(0,0,w,67,B("101315"));Line(0,67,w,67,line);
        int[] a={5,11,16,9,4};
        for(int i=0;i<5;i++)Box(x+i*6,y-a[i],3.6,a[i]*2,2==i?fg:ac,2);
        Txt("PHASE",x+40,y-1,22,fg,heavy);
        Line(x+134,22,x+134,46,B("34393A"));
        x+=153;
        double maxWidth=Math.Min(465,w-x-280);
        bool hover=Over(x-6,12,maxWidth,44);
        if(hover || Menu==1)Box(x-6,12,maxWidth,44,hot,9);
        bool connected=audio.Connected || audio.Source!=0 || host==null;
        Dot(x+10,y,4,Pause?mid:connected?ac:B("FFA169"));
        string name=audio.Source==0?(host==null?"Динамики (Realtek Audio)":audio.Device):audio.Source==1?"Тест 440 Гц  ·  без звука":"Демосигнал  ·  без звука";
        double nw=Txt(name,x+26,y-1,14,fg,strong,0,maxWidth-62);
        Icon("\uE70D",x+nw+44,y+1,mid,11);Hit(x-6,12,maxWidth,44,"menu1");
        Button(w-232,y,Pause?"\uE768":"\uE769","pause",Pause?"Продолжить · Пробел":"Пауза · Пробел",Pause);
        Button(w-187,y,"\uE740","full","Полный экран · F11");
        Line(w-156,22,w-156,46,line);
        Button(w-122,y,"\uE921","min","Свернуть");
        Button(w-76,y,host!=null && host.WindowState==WindowState.Maximized?"\uE923":"\uE922","max","Размер окна");
        Button(w-30,y,"\uE8BB","close","Закрыть");
    }
    void Numbers(bool hide,double margin){
        double top=hide?12:67,room=t-top,y=top+room*.48;
        double size=Math.Min(Math.Min(w*.052,66),room*.445);
        bool live=sample!=null && sample.Hz>0;
        double x=margin,split=x+Math.Min(335,w*.283);
        Txt("ЧАСТОТА ПИКА",x+2,y-size*.63,11.5,mid,strong);
        string hz=live?sample.Hz.ToString("0.0",ru):"—";
        double numberSize=hz.Length>=7?size*.93:size;
        double nw=Txt(hz,x,y+size*.10,numberSize,fg,digits);
        Txt("Гц",x+nw+10,y+size*.29,size*.35,ac,strong);
        Line(split-20,y-size*.56,split-20,y+size*.52,B("32383A"));
        Txt("УРОВЕНЬ ПИКА",split+6,y-size*.63,11.5,mid,strong);
        nw=Txt(live?sample.Level.ToString("0.0",ru).Replace("-","−"):"—",split+4,y+size*.10,size,fg,digits);
        Txt("дБFS",split+nw+14,y+size*.29,size*.32,ac,strong);
        int rate=sample!=null?sample.Rate:audio.Rate;
        string meta=rate>0?(rate/1000.0).ToString("0.###",ru)+" кГц   /   "+(sample!=null?sample.N:audio.Size).ToString("N0",ru)+" FFT   /   Δf "+(rate/(double)(sample!=null?sample.N:audio.Size)).ToString("0.00",ru)+" Гц":"WASAPI  /  LOOPBACK";
        if(Pause)meta="Ⅱ  ПАУЗА     "+meta;
        Txt(meta,x+2,t-21,12,Pause?ac:mid,mono);
    }
    void Footer(double margin){
        double y=h-38,x=margin;
        Line(0,h-76,w,h-76,line);Box(0,h-75,w,75,B("101315"));
        string[] modes={"Спектр","Полосы","История"};
        double step=w<940?99:116;
        Box(x-4,y-22,step*3+8,44,B("1B1F21"),11);
        for(int i=0;i<3;i++){
            double left=x+i*step;
            bool sel=i==Mode;
            if(sel || Over(left,y-18,step,36))Box(left,y-18,step,36,sel?ac:hot,8);
            Brush ink=sel?bg:mid;double xx=left+step*.5-35;
            for(int q=0;q<5;q++){
                double height=i==0?new int[]{3,8,14,7,4}[q]:i==1?new int[]{7,14,4,11,9}[q]:14;
                if(i==0 && q>0)Line(xx+(q-1)*3,y+6-new int[]{3,8,14,7,4}[q-1],xx+q*3,y+6-height,ink,1.6);
                if(i==1)Box(xx+q*3,y+7-height,2,height,ink,.8);
                if(i==2){dc.PushOpacity(.24+q*.18);Box(xx+q*3,y-7,2,height,ink,.6);dc.Pop();}
            }
            Txt(modes[i],left+step*.5+11,y-1,13.5,ink,strong,.5);
            Hit(left,y-19,step,38,"mode"+i);
        }
        x=w-margin;
        Button(x-12,y,"\uE890","hide","Скрыть панели · H");
        x-=58;
        if(Over(x-112,y-20,112,40) || Menu==3)Box(x-112,y-20,112,40,hot,8);
        Dot(x-95,y,7,ac);Txt("Фон",x-76,y-1,14,fg,strong);Icon("\uE70E",x-26,y,mid,11);
        Hit(x-112,y-20,112,40,"menu3");x-=123;
        if(Over(x-134,y-20,134,40) || Menu==2)Box(x-134,y-20,134,40,hot,8);
        Icon("\uE9E9",x-114,y,mid,16);Txt("FFT "+audio.Size.ToString("N0",ru),x-95,y-1,13.5,fg,strong);
        Icon("\uE70E",x-14,y,mid,11);Hit(x-134,y-20,134,40,"menu2");
    }
}
}

