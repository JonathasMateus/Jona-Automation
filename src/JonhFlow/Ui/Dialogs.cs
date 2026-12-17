using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using JonhFlow.Core;
using JonhFlow.Windows;
using static JonhFlow.Ui.Kit;
using static JonhFlow.Ui.Labels;
namespace JonhFlow.Ui;

internal static class Dialogs
{
    public static bool Alert(Window owner,string message,bool confirm,string? accept=null)
    {
        var w=new Window{Owner=owner,Title=confirm?L("Confirmar","Confirm"):L("Aviso","Notice"),
            Width=420,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
        Brand(w);
        var copy=T(message,15);copy.Margin=new(0,4,0,18);
        var buttons=Row();
        if(confirm)buttons.Children.Add(B(L("Cancelar","Cancel"),()=>w.DialogResult=false));
        buttons.Children.Add(B(accept ?? (confirm?L("Confirmar","Confirm"):L("OK","OK")),()=>w.DialogResult=true,true,confirm?"Danger":null));
        var head=Row(BrandIcon(40),T("   "+w.Title,20,confirm?"Warn":"Bad",true));
        buttons.HorizontalAlignment=HorizontalAlignment.Right;
        var body=Stack(head,copy,buttons);body.Margin=new(23);w.Content=body;
        if(confirm){((Button)buttons.Children[0]).IsCancel=true; w.Loaded+=(_,_)=>buttons.Children[0].Focus();}
        return w.ShowDialog()==true;
    }
    public static Shortcut? Key(Window owner, bool allowModifier = false)
    {
        Shortcut? selected = null;
        var w = new Window
        {
            Owner = owner,
            Title = L("Capturar tecla", "Capture key"),
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false
        };
        Brand(w);
        var content = Stack(BrandIcon(54),T(L("Pressione uma tecla ou combinação.", "Press a key or combination."), 18, "Ink", true),
            B(L("Cancelar", "Cancel"), () => w.Close())); content.Margin = new(24); w.Content = content;
        w.PreviewKeyDown += (_, e) =>
        {
            e.Handled = true; var k = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
            if (k == System.Windows.Input.Key.Escape) { w.Close(); return; }
            if (e.IsRepeat || k is System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl or System.Windows.Input.Key.LeftAlt or System.Windows.Input.Key.RightAlt
                or System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift or System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin) return;
            int vk = KeyInterop.VirtualKeyFromKey(k); if (vk < 8 || vk > 254) return;
            selected = new(vk, (int)Keyboard.Modifiers); w.DialogResult = true;
        };
        if (allowModifier) w.PreviewKeyUp += (_, e) =>
        {
            var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
            if (selected == null && key is System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl or System.Windows.Input.Key.LeftAlt or System.Windows.Input.Key.RightAlt
                or System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift or System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin)
            {
                selected = new(KeyInterop.VirtualKeyFromKey(key)); w.DialogResult = true;
            }
        };
        w.ShowDialog(); return selected;
    }
    public static List<(int X, int Y)> Points(Window owner, bool multiple)
    {
        var tool=(ToolWindow)(owner.Owner ?? owner);
        if(tool.Busy || tool.Picking) return [];
        var state=tool.WindowState;
        bool pinned=tool.Topmost;
        var result=new List<(int,int)>();
        var overlays=new List<Window>();
        var frame=new System.Windows.Threading.DispatcherFrame();
        bool ended=false,ready=false;
        (int X,int Y)? pending=null;
        void Finish(bool cancel){
            if(ended)return;
            ended=true;
            if(cancel)result.Clear();
            frame.Continue=false;
        }
        void Closed(object? sender, EventArgs args)=>Finish(true);
        void Changed(object? sender, EventArgs args)=>tool.Dispatcher.BeginInvoke(()=>Finish(true));
        tool.Picking=true;
        tool.Closed+=Closed;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=Changed;
        try{
            tool.Topmost=false;
            tool.WindowState=WindowState.Minimized;
            foreach(var screen in System.Windows.Forms.Screen.AllScreens){
                var w=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,
                    Background=new SolidColorBrush(Color.FromArgb(12,18,26,38)),Topmost=true,ShowInTaskbar=false,Cursor=Cursors.Cross};
                overlays.Add(w);
                var pos=T("",13,"Accent");
                var badge=Panel(Stack(T(L("Clique para escolher  •  Esc para cancelar","Click to select  •  Esc to cancel")),pos));
                badge.VerticalAlignment=VerticalAlignment.Top;badge.HorizontalAlignment=HorizontalAlignment.Center;badge.Margin=new(12);
                w.Content=new Grid{Children={badge}};
                w.MouseMove+=(_,e)=>{
                    if(Native.GetCursorPos(out var p))pos.Text=$"X  {p.X}     Y  {p.Y}";
                    badge.VerticalAlignment=e.GetPosition(w).Y<95?VerticalAlignment.Bottom:VerticalAlignment.Top;
                };
                w.PreviewMouseLeftButtonDown+=(_,e)=>{
                    e.Handled=true;
                    if(Native.GetCursorPos(out var p) && w.CaptureMouse())pending=(p.X,p.Y);
                    else Finish(true);
                };
                w.PreviewMouseLeftButtonUp+=(_,e)=>{
                    e.Handled=true;
                    if(pending is not {} point)return;
                    pending=null;w.ReleaseMouseCapture();result.Add(point);
                    if(!multiple)Finish(false);
                };
                w.LostMouseCapture+=(_,_)=>{if(pending!=null)Finish(true);};
                w.PreviewMouseRightButtonUp+=(_,e)=>{e.Handled=true;Finish(true);};
                w.PreviewKeyDown+=(_,e)=>{
                    e.Handled=true;
                    if(e.Key==System.Windows.Input.Key.Escape)Finish(true);
                    if(multiple && e.Key==System.Windows.Input.Key.Enter)Finish(false);
                };
                w.Deactivated+=(_,_)=>{if(ready) w.Dispatcher.BeginInvoke(()=>{if(!overlays.Any(o=>o.IsActive))Finish(true);});};
                w.Closed+=Closed;
                w.Show();var r=screen.Bounds;
                if(!Native.SetWindowPos(new WindowInteropHelper(w).Handle,-1,r.X,r.Y,r.Width,r.Height,0x10))
                    throw new System.ComponentModel.Win32Exception();
            }
            overlays[0].Activate();ready=true;
            if(!ended)System.Windows.Threading.Dispatcher.PushFrame(frame);
            return result;
        }finally{
            ready=false;
            tool.Closed-=Closed;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=Changed;
            foreach(var w in overlays)if(w.IsVisible)w.Close();
            if(tool.IsLoaded){
                tool.WindowState=state;tool.Topmost=pinned;
                if(owner.IsLoaded)owner.Activate();
            }
            tool.Picking=false;
        }
    }
    public static List<int> Chord(Shortcut b)
    {
        var keys = new List<int>(); if ((b.Modifiers & 2) != 0) keys.Add(17); if ((b.Modifiers & 1) != 0) keys.Add(18);
        if ((b.Modifiers & 4) != 0) keys.Add(16); if ((b.Modifiers & 8) != 0) keys.Add(91); keys.Add(b.Key); return keys;
    }
    public static Step? Edit(Window owner, Step source)
    {
        var s = Format.Copy(source);
        var w = new Window
        {
            Owner = owner,
            Title = Text(s.Kind),
            SizeToContent = SizeToContent.Height,
            Width = 440,
            MaxHeight = SystemParameters.WorkArea.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize
        };
        Brand(w);
        var body = Stack(Row(BrandIcon(42),T("   "+Text(s.Kind), 23, "Ink", true))); body.Margin = new(22);
        if (s.Kind is ActionKind.Click or ActionKind.MouseDown or ActionKind.MouseUp or ActionKind.Move or ActionKind.Wheel)
        {
            if (s.Kind != ActionKind.Move) body.Children.Add(Check(L("Usar coordenadas fixas", "Use fixed coordinates"), s.Fixed, v => s.Fixed = v));
            var x = Number(s.X, int.MinValue, int.MaxValue, v => s.X = v); var y = Number(s.Y, int.MinValue, int.MaxValue, v => s.Y = v);
            body.Children.Add(Row(Field("X", x), Field("Y", y)));
            body.Children.Add(B(L("Capturar posição", "Pick position"), () =>
            {
                var points = Points(w, false); if (points.Count > 0)
                {
                    x.Text = points[0].X.ToString(); y.Text = points[0].Y.ToString(); s.Fixed = true;
                    foreach (var c in body.Children.OfType<CheckBox>().Take(1)) c.IsChecked = true;
                }
            }));
            if (s.Kind is ActionKind.Click or ActionKind.MouseDown or ActionKind.MouseUp)
                body.Children.Add(Field(L("Botão", "Button"), Select(Enum.GetValues<PointerButton>(), s.Button, b => Text(b), v => s.Button = v), 220));
            if (s.Kind == ActionKind.Wheel)
            {
                body.Children.Add(Field(L("Rolagem (120 = um passo)", "Scroll (120 = one notch)"), Number(s.Delta, -120000, 120000, v => s.Delta = v), 220));
                body.Children.Add(Check(L("Horizontal", "Horizontal"), s.Horizontal, v => s.Horizontal = v));
            }
        }
        if (s.Kind is ActionKind.Chord or ActionKind.KeyDown or ActionKind.KeyUp)
        {
            var display = T(Keys(s.Keys), 17, "Accent", true);
            body.Children.Add(display); body.Children.Add(B(L("Capturar pelo teclado", "Capture from keyboard"), () =>
            {
                if (Key(w, true) is { } b) { s.Keys = s.Kind == ActionKind.Chord ? Chord(b) : [b.Key]; display.Text = Keys(s.Keys); }
            }));
            if (s.Kind != ActionKind.Chord) body.Children.Add(Check(L("Tecla estendida", "Extended key"), s.Extended, v => s.Extended = v));
        }
        if (s.Kind is ActionKind.Click or ActionKind.Loop) body.Children.Add(Field(L("Quantidade", "Count"), Number(s.Count, 1, 1000000, v => s.Count = v), 180));
        if (s.Kind is ActionKind.Click or ActionKind.Chord) body.Children.Add(Field(L("Pressionamento (ms)", "Hold time (ms)"), Number(s.Hold, 0, 604800000, v => s.Hold = v), 180));
        body.Children.Add(Field(L("Intervalo (ms)", "Interval (ms)"), Number(s.Interval, 0, 604800000, v => s.Interval = v), 180));
        body.Children.Add(Row(B(L("Aplicar", "Apply"), () =>
        {
            if (!Valid(body) || (s.Kind is ActionKind.Chord or ActionKind.KeyUp or ActionKind.KeyDown && s.Keys.Count == 0))
            {
                Error(w, new InvalidDataException(L("Revise os campos.", "Review the fields."))); return;
            }
            w.DialogResult = true;
        }, true),
            B(L("Cancelar", "Cancel"), () => w.Close())));
        w.Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; return w.ShowDialog() == true ? s : null;
    }
}

