using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using JonhFlow.Core;
using static JonhFlow.Ui.Labels;
namespace JonhFlow.Ui;
internal static partial class Kit
{
    internal static bool Dense;
    internal static SolidColorBrush Paint(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    internal static SolidColorBrush Tone(Module m, bool light)
    {
        string[] colors = light ? ["#195D9D","#6538A6","#006D65","#AE244A","#914900","#365782"]
            : ["#70B6FF","#C09CFF","#55DECA","#FF869D","#FFC379","#A6CAFA"];
        return Paint(colors[(int)m]);
    }
    internal static FrameworkElement Identity(bool large)
    {
        var mark = new Image { Width=large?125:96,Source=new BitmapImage(new Uri("pack://application:,,,/JonaAutomation;component/Assets/Wordmark.png")) };
        var name=Stack(mark);
        if(large) name.Children.Add(T(" A U T O M A T I O N",12,"Accent",true));
        name.VerticalAlignment=VerticalAlignment.Center;
        var symbol=BrandIcon(large?60:46);
        symbol.Margin=new(0,0,7,0);
        return new StackPanel { Orientation=Orientation.Horizontal, Children={symbol,name},VerticalAlignment=VerticalAlignment.Center };
    }
    // Native vector drawings based on the supplied Bento 07 artwork.
    internal static FrameworkElement Artwork(Module module, Brush ink)
    {
        var canvas=new Canvas {Width=220,Height=100};
        void Draw(Geometry shape, bool fill=false, double opacity=1, bool dots=false)
        {
            var path=new System.Windows.Shapes.Path {Data=shape,Stroke=ink,StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,Opacity=opacity,Fill=fill?ink:null};
            if(dots) path.StrokeDashArray=new DoubleCollection{2,3};
            canvas.Children.Add(path);
        }
        void Caption(string value,double x,double y)
        {
            var text=T(value,15); text.Foreground=ink;text.Width=70;text.TextAlignment=TextAlignment.Center;
            Canvas.SetLeft(text,x-35);Canvas.SetTop(text,y-16);canvas.Children.Add(text);
        }
        switch((int)module)
        {
            case 0:
                Draw(new EllipseGeometry(new Point(92,42),32,32),opacity:.25);
                Draw(new EllipseGeometry(new Point(92,42),20,20));
                Draw(Geometry.Parse("M92 42l8 46 10-14 13 20 9-6-13-19 19-5Z"));
                Caption("×10",161,50);
                break;
            case 1:
                Draw(Geometry.Parse("M46 58L92 33M124 33L171 58"),dots:true);
                Draw(new EllipseGeometry(new Point(30,67),18,18));
                Caption("1",30,73);
                Draw(new EllipseGeometry(new Point(108,24),18,18));
                Caption("2",108,30);
                Draw(new EllipseGeometry(new Point(187,67),18,18));
                Caption("3",187,73);
                break;
            case 2:
                Draw(new RectangleGeometry(new Rect(25,13,170,76),10,10));
                Draw(new RectangleGeometry(new Rect(36,24,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(36,42,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(55,24,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(55,42,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(74,24,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(74,42,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(93,24,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(93,42,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(112,24,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(112,42,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(131,24,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(131,42,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(150,24,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(150,42,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(169,24,14,12),2,2));
                Draw(new RectangleGeometry(new Rect(169,42,14,12),2,2));
                Caption("Ctrl   +   C",110,77);
                break;
            case 3:
                Draw(new RectangleGeometry(new Rect(8,13,39,56),19,19));
                Draw(Geometry.Parse("M8 36h39M27 13v23H8Q8 13 27 13"),true);
                Draw(Geometry.Parse("M53 43Q80 4 94 42"),dots:true);
                Draw(Geometry.Parse("M86 37l7 33 7-11 15-4Z"),true);
                Draw(new EllipseGeometry(new Point(141,15),5,5),true);
                Caption("REC",171,21);
                Draw(new RectangleGeometry(new Rect(126,32,88,38),6,6));
                Draw(Geometry.Parse("M135 43h69m-69 10h69m-52 9h35M144 40v14m16-14v14m16-14v14m16-14v14M20 88h180"));
                Draw(new EllipseGeometry(new Point(28,88),4,4),true);
                Draw(new EllipseGeometry(new Point(99,88),4,4),true);
                Draw(new EllipseGeometry(new Point(170,88),4,4),true);
                break;
            case 4:
                Draw(new RectangleGeometry(new Rect(2,4,70,29),6,6));
                Caption(L("Clique","Click"),37,24);
                Draw(Geometry.Parse("M72 18h37v17m38 15h36v16"));
                Draw(new RectangleGeometry(new Rect(71,35,76,30),6,6));
                Caption(L("Pausa","Pause"),109,56);
                Draw(new RectangleGeometry(new Rect(148,66,70,30),6,6));
                Caption("Enter",183,87);
                break;
            case 5:
                Draw(Geometry.Parse("M28 22H66M86 22H192"));
                Draw(new EllipseGeometry(new Point(76,22),10,10));
                Draw(Geometry.Parse("M28 50H137M157 50H192"));
                Draw(new EllipseGeometry(new Point(147,50),10,10));
                Draw(Geometry.Parse("M28 78H99M119 78H192"));
                Draw(new EllipseGeometry(new Point(109,78),10,10));
                break;
        }
        return new Viewbox {Child=canvas,Height=module==Module.Settings?70:82,MaxWidth=200,Stretch=Stretch.Uniform};
    }
}
