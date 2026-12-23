using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

namespace Frontier {
internal static class Design {
    public const string Ink="#141413", Paper="#FCF4E4", Muted="#BEB9AF", Faint="#ABA79F", Accent="#FFAF73", Orange="#FF683C", Line="#393733", Panel="#201F1D", Clear="Transparent", Green="#99D9B2";
    static Dictionary<string,Brush> cache=new Dictionary<string,Brush>();
    internal static Brush B(string color) {
        if(!cache.ContainsKey(color)) {
            var brush=(SolidColorBrush)new BrushConverter().ConvertFromString(color); brush.Freeze();
            cache[color]=brush;
        }
        return cache[color];
    }
    internal static readonly FontFamily Serif=new FontFamily("Georgia");
    internal static readonly FontFamily Sans=new FontFamily("Segoe UI");
    static readonly Dictionary<string,string> icons=new Dictionary<string,string>{
        {"play","M6,3 L20,12 6,21 Z"},
        {"heart","M12,21 L3.8,12.5 C-1.8,6.4 6.3,-1 12,5.6 C17.7,-1 25.8,6.4 20.2,12.5 Z"},
        {"box","M3,7 L12,2 21,7 21,17 12,22 3,17 Z M3,7 L12,12 21,7 M12,12 V22 M7.5,4.5 L16.5,9.5"},
        {"globe","M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M2,12 H22 M12,2 C6,7 6,17 12,22 C18,17 18,7 12,2"},
        {"lock","M5,10 H19 V21 H5 Z M8,10 V7 A4,4 0 0 1 16,7 V10 M12,14 V17"},
        {"unlock","M5,10 H19 V21 H5 Z M8,10 V7 A4,4 0 0 1 16,7 M12,14 V17"},
        {"check","M3,12 L9,18 21,5"},
        {"shield","M12,2 L21,5 V11 Q21,18 12,22 Q3,18 3,11 V5 Z M8,12 L11,15 16,9"},
        {"info","M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M12,11 V17 M12,7 V7.4"},
        {"help","M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M9,9 C9,4.8 16,5.5 15,9 C14.5,11 12,10.5 12,13.5 M12,17 V17.3"},
        {"user","M4,21 V19 Q4,14 12,14 Q20,14 20,19 V21 M16,7 A4,4 0 1 1 8,7 A4,4 0 1 1 16,7"},
        {"folder","M2,5 H9 L11,7 H22 V20 H2 Z M2,10 H22"},
        {"park","M3,4 H21 V8 H3 Z M5,8 V21 H19 V8 M10,12 H14"},
        {"right","M4,12 H20 M14,6 L20,12 14,18"},
        {"left","M20,12 H4 M10,6 L4,12 10,18"},
        {"down","M6,9 L12,15 18,9"},
        {"close","M5,5 L19,19 M19,5 L5,19"},
        {"min","M4,12 H20"},
        {"max","M5,5 H19 V19 H5 Z"},
        {"refresh","M21,4 V10 H15 M20,9 A8.5,8.5 0 1 0 20,16"},
        {"plus","M4,12 H20 M12,4 V20"},
        {"file","M5,2 H14 L20,8 V22 H5 Z M14,2 V8 H20 M9,13 H16 M9,17 H14"},
        {"pc","M2,4 H22 V17 H2 Z M12,17 V21 M7,21 H17"},
        {"warning","M12,2 L23,21 H1 Z M12,9 V13 M12,17 V17.3"},
        {"tag","M3,3 H12 L22,13 13,22 3,12 Z M8,8 L8.2,8.2"},
        {"gear","M10,2 H14 L15,5 18,6 21,6 23,10 20,12 20,14 22,17 19,20 16,19 14,22 10,22 8,19 5,20 2,17 4,14 4,11 1,9 3,6 6,6 9,5 Z M16,12 A4,4 0 1 1 8,12 A4,4 0 1 1 16,12"},
        {"star","M12,0 L14,9 23,12 14,15 12,24 10,15 1,12 10,9 Z"}
    };
    public static FrameworkElement Icon(string name,double size=18,string color=Paper) {
        var canvas=new Canvas{Width=24,Height=24};
        bool fill=name=="play"||name=="star";
        canvas.Children.Add(new Path{Data=Geometry.Parse(icons[name]),Stroke=fill?null:B(color),Fill=fill?B(color):null,
            StrokeThickness=name=="min"||name=="max"||name=="close"?1.45:1.85,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        return new Viewbox{Width=size,Height=size,Child=canvas};
    }
    public static FrameworkElement Mark(double size) {
        var canvas=new Canvas{Width=48,Height=48};
        canvas.Children.Add(new Path{Data=Geometry.Parse("M24,0 L30,14 41,7 34,18 48,24 34,30 41,41 30,34 24,48 18,34 7,41 14,30 0,24 14,18 7,7 18,14 Z M24,11 L19,24 24,37 29,24 Z"),Fill=B(Orange)});
        canvas.Children.Add(new Path{Data=Geometry.Parse("M24,15 L27,24 24,33 21,24 Z"),Fill=B(Paper)});
        return new Viewbox{Width=size,Height=size,Child=canvas};
    }
    public static FrameworkElement Wordmark(double width) {
        // Hand-lettered slab capitals. Preserve counter shapes when scaled.
        var glyphs=new Dictionary<char,string>{
            {'F',"M0,0 H50 V29 H38 L36,15 H22 V42 H32 L33,36 H43 V65 H33 L32,58 H22 V85 L29,87 V100 H0 V87 L5,85 V15 L0,13 Z"},
            {'R',"M0,0 H42 L51,9 V43 L43,51 51,59 V85 L55,87 V100 H35 L33,91 V63 L29,59 H22 V85 L27,87 V100 H0 V87 L5,85 V15 L0,13 Z M22,15 V44 H30 L34,40 V19 L30,15 Z"},
            {'O',"M10,0 H43 L53,10 V90 L43,100 H10 L0,90 V10 Z M21,15 L17,19 V81 L21,85 H32 L36,81 V19 L32,15 Z"},
            {'N',"M0,0 H24 L39,54 V15 L34,13 V0 H58 V13 L53,15 V100 H35 L19,44 V85 L24,87 V100 H0 V87 L5,85 V15 L0,13 Z"},
            {'T',"M0,0 H54 V31 H43 L41,15 H36 V85 L42,87 V100 H12 V87 L18,85 V15 H13 L11,31 H0 Z"},
            {'I',"M0,0 H29 V13 L23,15 V85 L29,87 V100 H0 V87 L6,85 V15 L0,13 Z"},
            {'E',"M0,0 H50 V29 H38 L36,15 H22 V42 H31 L32,35 H42 V65 H32 L31,58 H22 V85 H36 L38,71 H50 V100 H0 V87 L5,85 V15 L0,13 Z"}
        };
        var canvas=new Canvas{Height=100};
        double x=0;
        foreach(char c in "FRONTIER") {
            var g=Geometry.Parse(glyphs[c]);
            var path=new Path{Data=g,Fill=B("#FFF0D1")};
            Canvas.SetLeft(path,x); canvas.Children.Add(path); x+=g.Bounds.Width+5;
        }
        canvas.Width=x-5;
        var view=new Viewbox{Width=width,Child=canvas,HorizontalAlignment=HorizontalAlignment.Left};
        AutomationProperties.SetName(view,"Frontier");
        return view;
    }
    static BitmapImage sunset;
    public static Grid Art() {
        if(sunset==null) {
            sunset=new BitmapImage();
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("sunset.png")) {
                sunset.BeginInit(); sunset.CacheOption=BitmapCacheOption.OnLoad; sunset.StreamSource=stream; sunset.EndInit(); sunset.Freeze();
            }
        }
        var grid=new Grid {Background=new ImageBrush(sunset){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Right,AlignmentY=AlignmentY.Center},ClipToBounds=true};
        grid.Children.Add(new Border{Background=Shade(false,"#C612100D",0,"#9A15110D",.32,"#0014110F",.67)});
        grid.Children.Add(new Border{Background=Shade(true,"#00141413",0,"#00141413",.59,"#ED141413",1)});
        return grid;
    }
    public static Brush Shade(bool vert,string a,double x,string b,double y,string c,double z) {
        var brush=new LinearGradientBrush{StartPoint=new Point(),EndPoint=vert?new Point(0,1):new Point(1,0)};
        foreach(var s in new[]{new{v=a,p=x},new{v=b,p=y},new{v=c,p=z}})
            brush.GradientStops.Add(new GradientStop(((SolidColorBrush)B(s.v)).Color,s.p));
        return brush;
    }
    public static T Margin<T>(T elem,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement {
        elem.Margin=new Thickness(l,t,r,b); return elem;
    }
    public static TextBlock Text(string str,double size=14,string color=Paper,bool bold=false,bool serif=false) {
        return new TextBlock{Text=str,FontSize=size,Foreground=B(color),FontFamily=serif?Serif:Sans,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    public static TextBlock Single(string str,double size=14,string color=Paper,bool bold=false) {
        var t=Text(str,size,color,bold); t.TextWrapping=TextWrapping.NoWrap; t.TextTrimming=TextTrimming.CharacterEllipsis; t.ToolTip=str;return t;
    }
    public static StackPanel Stack(params UIElement[] elements) {
        var s=new StackPanel();
        foreach(var e in elements) if(e!=null)s.Children.Add(e);
        return s;
    }
    public static StackPanel Row(params UIElement[] elements) {
        var s=Stack(elements); s.Orientation=Orientation.Horizontal; s.VerticalAlignment=VerticalAlignment.Center;return s;
    }
    public static WrapPanel Wrap(params UIElement[] elements) {
        var w=new WrapPanel();
        foreach(var e in elements) if(e!=null)w.Children.Add(e);return w;
    }
    public static Grid Between(UIElement left,UIElement right,bool fixLeft=false) {
        var g=new Grid();
        var star=new GridLength(1,GridUnitType.Star);
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=fixLeft?GridLength.Auto:star});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=fixLeft?star:GridLength.Auto});
        g.Children.Add(left);Grid.SetColumn(right,1);g.Children.Add(right);
        return g;
    }
    public static Border Box(UIElement child,double pad=18,string bg=Panel,string border=Line,double radius=7) {
        return new Border{Background=B(bg),BorderBrush=B(border),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),Child=child};
    }
    public static Border Rule() {return new Border{Background=B(Line),Height=1};}
    public static Button Btn(string label,Action click,string icon=null,string kind="",string hint=null) {
        string color=kind=="primary"?"#1A110D":kind=="link"?Accent:kind=="quiet"?Muted:Paper;
        var b=new Button{Foreground=B(color),VerticalAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center};
        if(kind=="primary") { b.Background=B(Orange); b.BorderBrush=B(Orange); }
        if(kind=="link"||kind=="quiet"||kind=="bare") {
            b.Background=B(Clear);b.BorderBrush=B(Clear);b.Padding=new Thickness(10,6,10,6);b.MinHeight=34;
        }
        if(label=="") b.Content=Icon(icon,18,color);
        else b.Content=Row(icon==null?null:Margin(Icon(icon,18,color),0,0,9),new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center});
        AutomationProperties.SetName(b,label==""?hint??icon:label);
        if(hint!=null) b.ToolTip=hint;
        if(click!=null)b.Click+=(s,e)=>click();
        return b;
    }
    public static TextBox Input(string label,int length=128) {
        var t=new TextBox{MaxLength=length};
        AutomationProperties.SetName(t,label);return t;
    }
    public static ScrollViewer Scroll(UIElement element) {
        return new ScrollViewer{Content=element,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
    }
}
}
