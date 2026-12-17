using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using JonhFlow.Core;
using static JonhFlow.Ui.Labels;
namespace JonhFlow.Ui;

internal static partial class Kit
{
    public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
    public static void Theme(Preferences prefs)
    {
        Dense = prefs.Compact;
        Labels.English = prefs.Language == "en";
        string[] keys = ["Base", "Panel", "Line", "Accent", "Ink", "Muted", "Good", "Bad", "Tint", "Hover", "OnAccent", "Warn", "DangerSurface", "Raised"];
        string[] dark = ["#121821", "#19222F", "#344153", "#70B6FF", "#EDF3FF", "#ADBED4", "#34D399", "#FF8089", "#202B3B", "#29394E", "#111722", "#FBBF24", "#3B222B", "#233247"];
        string[] light = ["#F5F6F8", "#FFFFFF", "#D4D8DE", "#1E64A6", "#17191D", "#545B66", "#126947", "#BC2727", "#E6EFF9", "#D7E7F7", "#FFFFFF", "#925500", "#FFE6E9", "#EFF2F6"];
        for (int i = 0; i < keys.Length; i++)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString((prefs.Light ? light : dark)[i])); b.Freeze();
            Application.Current.Resources[keys[i]] = b;
        }
    }
    public static TextBlock T(string value, double size = 14, string color = "Ink", bool strong = false) => new()
    {
        Text = value,
        FontSize = size,
        Foreground = Brush(color),
        FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center
    };
    public static Button B(string label, Action action, bool primary = false, string? tone = null)
    {
        var b = new Button { Content = label, Margin = new(0, 2, 6, 2), MinHeight=36, MaxHeight=40, VerticalAlignment=VerticalAlignment.Bottom, MinWidth=72, ToolTip=label };
        if (primary) { b.Background = Brush("Accent"); b.BorderBrush = Brush("Accent"); b.Foreground = Brush("OnAccent"); b.FontWeight = FontWeights.SemiBold; }
        if (!primary) b.Background=Brush("Raised");
        if (tone=="Danger" || label==L("Excluir","Delete") || label==L("Restaurar padrões","Restore defaults"))
        {
            b.Background=Brush("DangerSurface");
            b.BorderBrush=Brush("DangerSurface");
            b.Foreground=Brush("Bad");
        }
        System.Windows.Automation.AutomationProperties.SetName(b,label);
        b.Click += (_, _) => action(); return b;
    }
    public static StackPanel Stack(params UIElement[] children) { var s = new StackPanel(); foreach (var c in children) s.Children.Add(c); return s; }
    public static WrapPanel Row(params UIElement[] children) { var s = new WrapPanel(); foreach (var c in children) s.Children.Add(c); return s; }
    public static Border Panel(UIElement content, int pad = 10) => new()
    {
        Child = content,
        Padding = new(Dense ? 6 : pad),
        Margin = new(0, 0, 0, Dense ? 6 : 12),
        Background = Brush("Panel"),
        BorderBrush = Brush("Line"),
        BorderThickness = new(1),
        CornerRadius = new(8)
    };
    public static FrameworkElement Field(string title, FrameworkElement input, double width = 130)
    {
        System.Windows.Automation.AutomationProperties.SetName(input,title);
        var label = T(title, 13, "Muted"); label.Margin = new(0, 0, 0, 5);
        var f = Stack(label, input); f.HorizontalAlignment=HorizontalAlignment.Left; f.Width = width; f.Margin = new(0, 2, 10, 4); return f;
    }
    public static TextBox Number(int value, int min, int max, Action<int> changed)
    {
        var n = new TextBox { TextAlignment=TextAlignment.Center, MinHeight=36, Text = value.ToString(CultureInfo.InvariantCulture) };
        bool Valid(out int x) => int.TryParse(n.Text, out x) && x >= min && x <= max;
        n.TextChanged += (_, _) => { bool ok = Valid(out var x); n.Tag = ok ? null : "invalid"; n.BorderBrush = Brush(ok ? "Line" : "Bad"); if (ok) changed(x); };
        n.ToolTip = $"{min:N0} … {max:N0}"; return n;
    }
    public static ComboBox Select<TValue>(IEnumerable<TValue> options, TValue selected, Func<TValue, string> name, Action<TValue> change) where TValue : notnull
    {
        var items = options.ToArray(); var c = new ComboBox { ItemsSource = items.Select(name).ToArray(), SelectedIndex = Array.IndexOf(items, selected) };
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) change(items[c.SelectedIndex]); }; return c;
    }
    public static bool Valid(DependencyObject root)
    {
        if (root is FrameworkElement { IsEnabled: false } || root is UIElement { Visibility: Visibility.Collapsed }) return true;
        if (root is TextBox { Tag: "invalid" }) return false;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) if (!Valid(VisualTreeHelper.GetChild(root, i))) return false;
        return true;
    }
    public static CheckBox Check(string label, bool value, Action<bool> change)
    {
        var c = new CheckBox { Content = label, IsChecked = value }; c.Click += (_, _) => change(c.IsChecked == true); return c;
    }
    public static Image Logo(double size) => new() { Width = size, Height = size, Source = new BitmapImage(new Uri("pack://application:,,,/JonaAutomation;component/Assets/JonhFlow.png")) };
    public static Image BrandIcon(double size) => new() {Width=size,Height=size,Stretch=Stretch.Uniform,
        Source=new BitmapImage(new Uri("pack://application:,,,/JonaAutomation;component/Assets/JonaAutomation-icon.png"))};
    public static void Brand(Window window)
    {
        window.Icon=new BitmapImage(new Uri("pack://application:,,,/JonaAutomation;component/Assets/JonaAutomation-icon.png"));
    }
    public static void Error(Window w, Exception e) => Dialogs.Alert(w,e.Message,false);
    public static bool Confirm(Window w, string msg) => Dialogs.Alert(w,msg,true);
    public static void Fit(Window w, double width, double height)
    {
        w.Style = (Style)Application.Current.FindResource(typeof(Window));
        var area = SystemParameters.WorkArea; w.Width = Math.Min(width, area.Width); w.Height = Math.Min(height, area.Height);
        w.MinWidth = Math.Min(410, area.Width); w.MinHeight = Math.Min(280, area.Height); w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }
}

