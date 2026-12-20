using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using System.IO;
using System.Globalization;
using System.Reflection;

[assembly:AssemblyTitle("PHASE • Спектроанализатор")]
[assembly:AssemblyProduct("PHASE")]
[assembly:AssemblyVersion("1.0.0.0")]
namespace Phase {
sealed class App:Window {
    Visualizer panel;
    WindowState previous;
    public bool Full;
    WindowChrome chrome=new WindowChrome{CaptionHeight=0,GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false};
    [STAThread]static void Main(string[] args){
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.GetCultureInfo("ru-RU");
        if(args.Length==1 && args[0]=="/verify"){Verify.Run();return;}
        new Application().Run(new App());
    }
    public App(){
        WindowStyle=WindowStyle.None;WindowChrome.SetWindowChrome(this,chrome);
        Background=new SolidColorBrush(Color.FromRgb(12,14,16));
        Title="PHASE  /  Спектроанализатор";
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(1280,SystemParameters.WorkArea.Width*.91);Height=Math.Min(790,SystemParameters.WorkArea.Height*.91);
        MinWidth=820;MinHeight=520;
        panel=new Visualizer(this);Content=panel;
        Loaded+=delegate{panel.Go();};
        Closed+=delegate{panel.Stop();};
        StateChanged+=delegate{panel.InvalidateVisual();};
        PreviewKeyDown+=delegate(object s,KeyEventArgs e){
            if(e.IsRepeat)return;
            switch(e.Key){
                case Key.F11:case Key.F:ToggleFull();break;
                case Key.Escape:if(panel.Menu!=0)panel.Menu=0;else if(Full) ToggleFull();else panel.FocusMode=false;break;
                case Key.Space:panel.Do("pause");break;
                case Key.D1:case Key.NumPad1:panel.Do("mode0");break;
                case Key.D2:case Key.NumPad2:panel.Do("mode1");break;
                case Key.D3:case Key.NumPad3:panel.Do("mode2");break;
                case Key.B:panel.Do("photo"+((panel.Photo+1)%3));break;
                case Key.C:panel.Do("color"+((panel.Theme+1)%4));break;
                case Key.H:panel.Do("hide");break;
                case Key.D:panel.Do(panel.audio.Source==0?"src2":"src0");break;
                case Key.T:panel.Do(panel.audio.Source==1?"src0":"src1");break;
                default:return;
            }
            e.Handled=true;panel.Wake();
        };
    }
    public void Maximize(){
        if(Full){ToggleFull();return;}
        WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    }
    public void ToggleFull(){
        if(!Full){
            previous=WindowState;WindowState=WindowState.Normal;
            Full=true;WindowChrome.SetWindowChrome(this,null);ResizeMode=ResizeMode.NoResize;
            WindowState=WindowState.Maximized;
        }else{
            Full=false;WindowState=WindowState.Normal;ResizeMode=ResizeMode.CanResize;
            WindowChrome.SetWindowChrome(this,chrome);WindowState=previous;
        }
        panel.FocusMode=false;panel.Menu=0;panel.Wake();
    }
}
}
