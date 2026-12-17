using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using JonhFlow.Core;
using JonhFlow.Ui;
namespace JonhFlow.Tests;

internal static class EditorChecks
{
    private static IEnumerable<T> Controls<T>(DependencyObject node) where T : DependencyObject
    {
        if (node is T item) yield return item;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (var child in Controls<T>(VisualTreeHelper.GetChild(node, i))) yield return child;
    }
    private static Button Button(Window window, string label) => Controls<Button>(window).First(x => Equals(x.Content, label));
    private static void Click(Window window, string label) => Button(window, label).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    private static void Dialog(Action<Window> apply, Action open)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        Exception? error = null;
        dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            var dialog = Application.Current.Windows.OfType<Window>().Last(w => w.IsVisible && w.Owner != null);
            try { apply(dialog); } catch (Exception e) { error = e; dialog.Close(); }
        });
        open(); if (error != null) throw error;
    }
    internal static void CancelPoint(ToolWindow w)
    {
        var model=(ToolViewModel)w.DataContext;
        var step=model.Project.Steps[0];
        step.X=-42;step.Y=0;step.Fixed=false;
        w.Topmost=true;w.WindowState=WindowState.Maximized;
        bool minimized=false;
        w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,()=>{
            var layer=Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.IsVisible && x.Cursor==Cursors.Cross);
            if(layer==null)return;
            minimized=w.Picking && w.WindowState==WindowState.Minimized;
            layer.RaiseEvent(new KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(layer),0,Key.Escape){RoutedEvent=UIElement.PreviewKeyDownEvent});
        });
        Click(w,"Escolher posição");
        Check(minimized && w.WindowState==WindowState.Maximized && w.Topmost && !w.Picking,"Picker restoration");
        Check(!model.Engine.Active && !step.Fixed && step.X==-42 && step.Y==0,"Picker cancellation");
        Check(!Application.Current.Windows.OfType<Window>().Any(x=>x.Cursor==Cursors.Cross),"Overlay leaked");
    }
    internal static void Studio(ToolWindow w)
    {
        var model = (ToolViewModel)w.DataContext;
        Controls<ComboBox>(w).First().SelectedItem = "Grupo";
        Dialog(d => Click(d, "Aplicar"), () => Click(w, "+ Adicionar"));
        Click(w, "Abrir grupo"); w.UpdateLayout();
        Controls<ComboBox>(w).First().SelectedItem = "Espera";
        Dialog(d => { Controls<TextBox>(d).Single().Text = "20"; Click(d, "Aplicar"); }, () => Click(w, "+ Adicionar"));
        Click(w, "Duplicar"); var group = model.Project.Steps.Last();
        Check(group.Children.Count == 2 && !ReferenceEquals(group.Children[0], group.Children[1]), "Independent duplicate");
        Dialog(d => { Controls<TextBox>(d).Single().Text = "35"; Click(d, "Aplicar"); }, () => Click(w, "Editar"));
        Click(w, "Mover para cima"); Check(group.Children[0].Interval == 35, "Order");
        Click(w, "Executar seleção"); Check(SpinWait.SpinUntil(() => !model.Engine.Active, 3000), "Selection");
        // Wait for the presentation timer to re-enable the editor before further user actions.
        var frame = new DispatcherFrame(); var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; }; timer.Start(); Dispatcher.PushFrame(frame);
        Click(w, "Excluir"); Click(w, "‹ Grupo anterior"); w.UpdateLayout();
        Check(group.Children.Count == 1 && group.Children[0].Interval == 20, "Delete or parent navigation");
    }
    internal static void Keyboard(ToolWindow w)
    {
        var model = (ToolViewModel)w.DataContext;
        Controls<Expander>(w).First().IsExpanded=true;w.UpdateLayout();
        Dialog(editor =>
        {
            Dialog(capture =>
            {
                var key = new KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(capture), 0, Key.B) { RoutedEvent = UIElement.PreviewKeyDownEvent };
                capture.RaiseEvent(key);
            }, () => Click(editor, "Capturar pelo teclado"));
            Controls<TextBox>(editor).First().Text = "37"; Click(editor, "Aplicar");
        }, () => Click(w, "+ Adicionar"));
        var step = model.Project.Steps.Last(); Check(step.Keys.SequenceEqual([66]) && step.Hold == 37, "Physical key capture dialog");
        Check(Dialogs.Chord(new(69, 6)).SequenceEqual([17, 16, 69]), "Ctrl+Shift+E order");
    }
    internal static void Multi(ToolWindow w)
    {
        var model = (ToolViewModel)w.DataContext;
        Dialog(d =>
        {
            var numbers = Controls<TextBox>(d).ToArray(); numbers[0].Text = "-1234"; numbers[1].Text = "219";
            var check = Controls<CheckBox>(d).First(); check.IsChecked = true; check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Controls<ComboBox>(d).First().SelectedIndex = 4;
            numbers[2].Text = "3"; numbers[3].Text = "14"; numbers[4].Text = "42"; Click(d, "Aplicar");
        }, () => Click(w, "+ Adicionar"));
        var s = model.Project.Steps.Last(); Check(s.Fixed && s.X == -1234 && s.Y == 219 && s.Count == 3 && s.Hold == 14 && s.Interval == 42 && s.Button == PointerButton.X2, "Point editing");
        w.UpdateLayout();Click(w,"Duplicar");w.UpdateLayout();
        var x=Controls<TextBox>(w).First(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="X");
        x.Text="0";Click(w,"Aplicar");
        Check(model.Project.Steps.Count==2 && s.X==-1234 && model.Project.Steps[1].X==0 && model.Project.Steps[1].Hold==14,"Inline point edits only the selected row");
    }
}


