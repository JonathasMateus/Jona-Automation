using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using JonhFlow.Core;
using ClickMode = JonhFlow.Core.ClickMode;
using Microsoft.Win32;
using static JonhFlow.Ui.Labels;
using static JonhFlow.Ui.Kit;
namespace JonhFlow.Ui;

internal sealed partial class ToolWindow
{
    private void Clicker()
    {
        var s = P.Steps[0];
        var parts = new[] { s.Interval / 3600000, s.Interval / 60000 % 60, s.Interval / 1000 % 60, s.Interval % 1000 };
        string[] labels = [L("Horas", "Hours"), L("Minutos", "Minutes"), L("Segundos", "Seconds"), L("Milissegundos", "Milliseconds")];
        int[] units = [3600000,60000,1000,1];
        var cps=T("",13,"Muted");
        void Rate(){
            double period=Math.Max(s.Interval,P.ClickMode==ClickMode.Double?35:s.Hold);
            cps.Text=s.Interval<=0?L("Informe um intervalo maior que zero","Enter an interval greater than zero"):
                $"{1000/period:0.##} {L("ciclos/s","cycles/s")}   ·   {(P.ClickMode==ClickMode.Double?2000:1000)/period:0.##} {L("cliques/s","clicks/s")}   ·   "+
                (s.Fixed?$"X {s.X}    Y {s.Y}":L("O clique segue o mouse.","Click follows the cursor."));
        }
        var fields=new List<UIElement>();
        for(int i=0;i<4;i++){
            int index=i;
            var number=Number(parts[i],0,i==0?167:i==3?999:59,v=>{
                parts[index]=v;s.Interval=parts.Select((x,j)=>x*units[j]).Sum();Rate();app.Dirty();
            });
            var unit=T(labels[i]);unit.HorizontalAlignment=HorizontalAlignment.Center;unit.Margin=new(0,0,0,5);
            System.Windows.Automation.AutomationProperties.SetName(number,labels[i]);
            var field=Stack(unit,number);field.Margin=new(3,0,3,0);fields.Add(field);
        }
        Rate();edit.Children.Add(Section(L("Intervalo entre cliques","Click interval"),Equal(fields.ToArray())));
        var opt=Stack();
        var hold = Field(L("Manter por (ms)", "Hold for (ms)"), Number(Math.Max(1, s.Hold), 1, 604800000, v => { s.Hold = v; Rate(); app.Dirty(); }), 130);
        hold.Visibility = P.ClickMode == ClickMode.Hold ? Visibility.Visible : Visibility.Collapsed;
        var mode = Select(Enum.GetValues<ClickMode>(), P.ClickMode, x => Text(x), v =>
        {
            P.ClickMode = v; s.Hold = v == ClickMode.Hold && int.TryParse(((TextBox)((StackPanel)hold).Children[1]).Text, out var ms) ? Math.Max(1, ms) : 0;
            hold.Visibility = v == ClickMode.Hold ? Visibility.Visible : Visibility.Collapsed; Rate(); app.Dirty();
        });
        opt.Children.Add(Row(Field(L("Botão do mouse", "Mouse button"), Select(Enum.GetValues<PointerButton>(), s.Button, x => Text(x), v => { s.Button = v; app.Dirty(); }), 126), Field(L("Tipo", "Type"), mode, 121),hold));
        var count=Field(L("Vezes","Times"),Number(P.Count,1,1000000,v=>{P.Count=v;app.Dirty();}),124);
        var duration=Field(L("Duração (ms)","Duration (ms)"),Number(P.Duration,1,604800000,v=>{P.Duration=v;app.Dirty();}),124);
        void Update(){count.Visibility=P.End==EndMode.Count?Visibility.Visible:Visibility.Collapsed;duration.Visibility=P.End==EndMode.Duration?Visibility.Visible:Visibility.Collapsed;}
        var repeat=Select(Enum.GetValues<EndMode>(),P.End,TextEnd,v=>{P.End=v;Update();app.Dirty();});
        string TextEnd(EndMode v)=>Text(v);
        Update();
        var options=(WrapPanel)opt.Children[0];
        options.Children.Add(Field(L("Repetir","Repeat"),repeat,148));options.Children.Add(count);options.Children.Add(duration);
        edit.Children.Add(Section(L("Opções de clique e repetição","Click and repeat options"),opt));
        var x=Number(s.X,int.MinValue,int.MaxValue,v=>{s.X=v;Rate();app.Dirty();});
        var y=Number(s.Y,int.MinValue,int.MaxValue,v=>{s.Y=v;Rate();app.Dirty();});
        x.IsEnabled=y.IsEnabled=s.Fixed;
        var target=Select(new[]{false,true},s.Fixed,v=>v?L("Posição fixa","Fixed position"):L("Seguir cursor","Follow cursor"),
            v=>{s.Fixed=x.IsEnabled=y.IsEnabled=v;Rate();app.Dirty();});
        var pick=B(L("Escolher posição","Pick position"),()=>Modal(()=>{
            var points=Dialogs.Points(this,false);if(points.Count==0)return;
            target.SelectedIndex=1;x.Text=points[0].X.ToString();y.Text=points[0].Y.ToString();Rate();
        }));
        pick.VerticalAlignment=VerticalAlignment.Bottom;pick.Margin=new(0,0,10,4);
        edit.Children.Add(Section(L("Posição do cursor","Cursor position"),Stack(
            Row(Field(L("Alvo","Target"),target,145),pick,Field("X",x,88),Field("Y",y,88)),
            Row(Field(L("Iniciar após (ms)","Start delay (ms)"),Number(P.StartDelay,0,86400000,v=>{P.StartDelay=v;app.Dirty();}),145),
            B(L("Abrir perfil","Open profile"),()=>Import(true)),B(L("Salvar perfil","Save profile"),()=>Export(profile:true))))));
        edit.Children.Add(cps);
    }
    private void Repetition()
    {
        var count = Field(L("Quantidade", "Count"), Number(P.Count, 1, 1000000, v => { P.Count = v; app.Dirty(); }), 95);
        var duration = Field(L("Duração (ms)", "Duration (ms)"), Number(P.Duration, 1, 604800000, v => { P.Duration = v; app.Dirty(); }), 125);
        void Visible() { count.Visibility = P.End == EndMode.Count ? Visibility.Visible : Visibility.Collapsed; duration.Visibility = P.End == EndMode.Duration ? Visibility.Visible : Visibility.Collapsed; }
        var mode = Select(Enum.GetValues<EndMode>(), P.End, x => Text(x), v => { P.End = v; Visible(); app.Dirty(); }); Visible();
        var fields = Row(Field(L("Repetição", "Repeat"), mode, 145), count, duration,
            Field(L("Atraso inicial (ms)", "Start delay (ms)"), Number(P.StartDelay, 0, 86400000, v => { P.StartDelay = v; app.Dirty(); }), 130));
        if (M is Module.MacroRecorder or Module.MacroStudio)
        {
            var speeds = new[] { 0.1, 0.25, 0.5, 0.75, 1, 1.25, 1.5, 2, 4, 8, 16, P.Speed }.Distinct().Order().ToArray();
            fields.Children.Add(Field(L("Velocidade", "Speed"), Select(speeds, P.Speed, v => $"{v:0.##}×", v => { P.Speed = v; app.Dirty(); Reload(); }), 103));
        }
        if(M is Module.MultiClicker or Module.AutoKeyboard){
            fields.Children[0].SetValue(WidthProperty,133d);
            fields.Children[1].SetValue(WidthProperty,80d);
            fields.Children[3].SetValue(WidthProperty,121d);
            fields.Children.Add(B(L("Abrir perfil","Open profile"),()=>Import(true)));
            fields.Children.Add(B(L("Salvar perfil","Save profile"),()=>Export(profile:true)));
        }
        edit.Children.Add(Section(L("Execução","Playback"),fields));
    }
    private string? FilePath(bool save, string name, bool settings = false, bool profile = false)
    {
        FileDialog d = save ? new SaveFileDialog() : new OpenFileDialog();
        var folder = Path.Combine(app.Files.DirectoryPath, "Profiles", M.ToString());
        if (profile) { Directory.CreateDirectory(folder); d.InitialDirectory = folder; }
        d.Filter = (settings ? L("Configurações", "Settings") : L("Projeto Jona Automation", "Jona Automation project")) + " (*.json)|*.json";
        d.DefaultExt = ".json"; d.AddExtension = true; if (save) d.FileName = name;
        return d.ShowDialog(this) == true ? d.FileName : null;
    }
    private void Export(bool studio = false, bool profile = false)
    {
        Modal(() =>
        {
            if (!Valid(edit)) throw new InvalidDataException(L("Revise os campos.", "Review the fields."));
            var project = studio ? Format.Copy(P) : P; if (studio) project.Module = Module.MacroStudio;
            if (FilePath(true, Name(project.Module), profile: profile) is { } path) Storage.Write(path, project);
        });
    }
    private void Import(bool profile = false)
    {
        Modal(() =>
        {
            if (FilePath(false, "", profile: profile) is not { } path) return;
            var p = Storage.Read<Project>(path);
            if (M == Module.MacroStudio && p.Module == Module.MacroRecorder) p.Module = M;
            if (p.Module != M) throw new InvalidDataException(L("O arquivo pertence a outra ferramenta.", "The file belongs to another tool."));
            if (P.Steps.Count > 0 && !Confirm(this, L("Substituir a sequência atual?", "Replace the current sequence?"))) return;
            vm.Replace(p); parents.Clear(); level = p.Steps; app.Dirty(); Build();
        });
    }
    private void RecorderView()
    {
        var save=B(L("Salvar","Save"),()=>Export());
        var studio=B(L("Editar no Studio","Edit in Studio"),()=>{
            var project=Format.Copy(P);project.Module=Module.MacroStudio;Format.Validate(project);
            if(!Confirm(this,L("Abrir a gravação no Studio e substituir a sequência do editor?","Open recording in Studio and replace the editor sequence?")))return;
            app.PendingStudio=project; Close();
        });
        var export=B(L("Exportar","Export"),()=>Export(true));
        save.IsEnabled=studio.IsEnabled=export.IsEnabled=P.Steps.Count>0;
        var review=new ListBox{Height=145,Background=Brush("Base"),Foreground=Brush("Ink"),BorderBrush=Brush("Line"),
            ItemsSource=P.Steps.Select((s,i)=>$"{i+1:00}     {Text(s.Kind)}     {Detail(s)}     ·     {s.Interval} ms")};
        edit.Children.Add(Section(P.Steps.Count==0?L("Nenhuma gravação ainda","No recording yet"):L("Última macro","Last macro")+$"   ·   {P.Steps.Count}   ·   {P.Steps.Sum(Span)/1000:0.##} s",
            Stack(review,Equal(B(L("Abrir","Open"),()=>Import()),save,studio,export))));
        edit.Children.Add(T(L("A gravação inclui teclas e movimentos. Evite senhas e dados pessoais.","Recording includes keys and movement. Avoid passwords and personal data."),13,"Muted"));
    }
    private sealed record TimelineRow(int No, string Start, string Action, string Details, string Interval, Step Step);
    private void Editor()
    {
        var panel=Stack();
        var properties=Stack();
        if(M==Module.MacroStudio){
            edit.Children.Add(Section(L("Projeto","Project"),Equal(
                B(L("Novo","New"),()=>{
                    if(P.Steps.Count>0 && !Confirm(this,L("Limpar a sequência atual?","Clear current sequence?")))return;
                    vm.Replace(Project.New(M));parents.Clear();level=P.Steps;Build();app.Dirty();
                }),B(L("Abrir","Open"),()=>Import(true)),B(L("Salvar","Save"),()=>Export(profile:true)),
                B(L("Importar","Import"),()=>Import()),B(L("Exportar","Export"),()=>Export()))));
        }
        var buttons = Row(); ActionKind[] types = M switch
        {
            Module.MultiClicker => [ActionKind.Click],
            Module.AutoKeyboard => [ActionKind.Chord, ActionKind.KeyDown, ActionKind.KeyUp, ActionKind.Delay],
            _ => Enum.GetValues<ActionKind>()
        };
        var kind = types[0];
        if (types.Length > 1) { var c = Select(types, kind, x => Text(x), v => kind = v); c.Width = 150; c.Margin = new(0, 2, 6, 2); buttons.Children.Add(c); }
        buttons.Children.Add(B(L("+ Adicionar", "+ Add"), () => Modal(() =>
        {
            var s = Dialogs.Edit(this, new Step { Kind = kind, Fixed = kind == ActionKind.Move || M==Module.MultiClicker, Interval = kind is ActionKind.Group or ActionKind.Loop ? 0 : 100 });
            if (s != null) { level.Add(s); Changed(level.Count - 1); }
        }), true));
        if(M==Module.AutoKeyboard){
            var pending=new Step{Kind=ActionKind.Chord,Interval=100};
            var capture=B(L("Capturar teclas","Capture keys"),()=>{});
            var add=B(L("Adicionar","Add"),()=>{
                if(pending.Kind!=ActionKind.Chord && pending.Keys.Count>1){Error(this,new InvalidDataException(L("Selecione uma única tecla.","Select one key.")));return;}
                if(!Valid(properties))return;
                if(pending.Keys.Count==0){Error(this,new InvalidDataException(L("Escolha uma tecla ou combinação","Choose a key or shortcut")));return;}
                level.Add(Format.Copy(pending));Changed(level.Count-1);
            });
            capture.Click+=(_,_)=>Modal(()=>{
                capture.Content=L("Pressione as teclas…","Press keys…");
                try{if(Dialogs.Key(this,true) is {} key)pending.Keys=Dialogs.Chord(key);}
                finally{capture.Content=pending.Keys.Count>0?Keys(pending.Keys):L("Capturar teclas","Capture keys");}
            });
            var hold=Field(L("Manter (ms)","Hold (ms)"),Number(100,1,604800000,v=>pending.Hold=v),108);
            hold.Visibility=Visibility.Collapsed;
            var modes=new[]{L("Pressionar e soltar","Press and release"),L("Manter","Hold"),L("Pressionar","Press"),L("Soltar","Release")};
            var select=Select(modes,modes[0],v=>v,v=>{
                int idx=Array.IndexOf(modes,v);
                pending.Kind=idx==2?ActionKind.KeyDown:idx==3?ActionKind.KeyUp:ActionKind.Chord;
                pending.Hold=idx==1?Math.Max(1,int.TryParse(((TextBox)((StackPanel)hold).Children[1]).Text,out int ms)?ms:100):0;
                hold.Visibility=idx==1?Visibility.Visible:Visibility.Collapsed;
            });

            var quick=Row(capture,Field(L("Modo","Mode"),select,173),hold,add);
            var more=new Expander{Header=L("Mais ações e arquivos","More actions and files"),Content=buttons,Foreground=Brush("Ink")};
            more.Margin=new(0,4,0,2);
            properties.Children.Add(Stack(quick,more));
        }
        if (M == Module.MultiClicker) buttons.Children.Insert(0,B(L("Marcar ponto", "Mark point"), () => Modal(() =>
        {
            foreach (var (x, y) in Dialogs.Points(this, false)) {level.Add(new() { Fixed = true, X = x, Y = y }); Changed(level.Count - 1);}
        })));
        if (parents.Count > 0) buttons.Children.Add(B(L("‹ Grupo anterior", "‹ Parent group"), () => { level = parents.Pop(); Build(); }));
        if(M!=Module.MacroStudio){
            buttons.Children.Add(B(L("Importar","Import"),()=>Import()));
            buttons.Children.Add(B(L("Exportar","Export"),()=>Export()));
        }
        if(M==Module.MultiClicker)panel.Children.Add(buttons);
        var view = new GridView { AllowsColumnReorder = false };
        void Column(string title, string binding, double width) => view.Columns.Add(new() { Header = title, DisplayMemberBinding = new Binding(binding), Width = width });
        Column("#", "No", 46); if (M == Module.MacroStudio) Column(L("Tempo", "Time"), "Start", 99);
        Column(L("Ação", "Action"), "Action", 120); Column(L("Parâmetros", "Parameters"), "Details", 186); Column(L("Intervalo", "Interval"), "Interval", 100);
        list = new ListView { View = view, Height = M==Module.MacroStudio?110:124, Margin = new(0, 7, 0, 7), SelectionMode = SelectionMode.Extended, AllowDrop = true };
        list.MouseDoubleClick += (_, _) => { if (Selected() is { Kind: ActionKind.Group or ActionKind.Loop } group) Enter(group); else EditSelected(); };
        System.Windows.Point origin = default; Step? dragged = null; list.PreviewMouseLeftButtonDown += (_, e) => origin = e.GetPosition(list);
        list.MouseMove += (_, e) =>
        {
            var p = e.GetPosition(list); if (e.LeftButton == MouseButtonState.Pressed && Math.Abs(p.Y - origin.Y) > SystemParameters.MinimumVerticalDragDistance &&
            list.SelectedItem is TimelineRow r)
            {
                dragged = r.Step;
                try { DragDrop.DoDragDrop(list, new DataObject("JonhFlow.TimelineRow", "move"), DragDropEffects.Move); }
                finally { dragged = null; }
            }
        };
        list.Drop += (_, e) =>
        {
            if (dragged == null || !e.Data.GetDataPresent("JonhFlow.TimelineRow")) return;
            var container = ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) as ListViewItem;
            int to = container?.Content is TimelineRow target ? level.IndexOf(target.Step) : level.Count - 1; Move(level.IndexOf(dragged), to);
        };
        var table=new Grid();
        table.Children.Add(list);
        var empty=T(M==Module.MultiClicker?L("Marque o primeiro lugar onde deseja clicar.","Add a point or capture a sequence."):L("Selecione o tipo de ação e clique em Adicionar.","Choose an action type and click Add."),14,"Muted");
        empty.HorizontalAlignment=HorizontalAlignment.Center;
        empty.Margin=new(18,25,18,0);
        empty.IsHitTestVisible=false;
        list.ItemContainerGenerator.ItemsChanged+=(_,_)=>empty.Visibility=list.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
        table.Children.Add(empty);
        panel.Children.Add(table); Reload();
        empty.Visibility=level.Count==0?Visibility.Visible:Visibility.Collapsed;
        var actions = Row(B(L("Editar", "Edit"), EditSelected), B(L("Duplicar", "Duplicate"), () => { int i = Index(); if (i >= 0) { level.Insert(i + 1, Format.Copy(level[i])); Changed(i + 1); } }),
            B(L("Mover para cima","Move up"), () => Move(Index(), Index() - 1)), B(L("Mover para baixo","Move down"), () => Move(Index(), Index() + 1)), B(L("Excluir", "Delete"), () =>
            {
                var rows = Selection(); if (rows.Count == 0) return; int i = Index(); foreach (var s in rows) level.Remove(s); Changed(Math.Min(i, level.Count - 1));
            }));
        if (M == Module.MacroStudio)
        {
            actions.Children.Add(B(L("Abrir grupo", "Open group"), () => { if (Selected() is { Kind: ActionKind.Group or ActionKind.Loop } s) Enter(s); }));

        }
        void SelectionState(){
            int i=Index();
            actions.IsEnabled=i>=0;
            actions.Children[2].IsEnabled=i>0;
            actions.Children[3].IsEnabled=i>=0 && i<level.Count-1;
            if(M==Module.MacroStudio)actions.Children[5].Visibility=Selected()?.Kind is ActionKind.Group or ActionKind.Loop?Visibility.Visible:Visibility.Collapsed;
        }
        list.SelectionChanged+=(_,_)=>{
            SelectionState();
            int keep=M==Module.MultiClicker?0:1;
            while(properties.Children.Count>keep)properties.Children.RemoveAt(keep);
            if(M==Module.MultiClicker && Selected()==null)properties.Children.Add(T(L("Selecione uma linha para editar ou remarcar.","Select a row to edit or pick again."),14,"Muted"));
            if(Selected() is {} current && M!=Module.AutoKeyboard){
                var draft=Format.Copy(current);
                var row=Row();
                if(M==Module.MultiClicker){
                    var x=Number(draft.X,int.MinValue,int.MaxValue,v=>{draft.X=v;draft.Fixed=true;});
                    var y=Number(draft.Y,int.MinValue,int.MaxValue,v=>{draft.Y=v;draft.Fixed=true;});
                    row.Children.Add(Field("X",x,88));row.Children.Add(Field("Y",y,88));
                    row.Children.Add(Field(L("Botão","Button"),Select(Enum.GetValues<PointerButton>(),draft.Button,v=>Text(v),v=>draft.Button=v),120));
                    row.Children.Add(Field(L("Cliques","Clicks"),Number(draft.Count,1,1000000,v=>draft.Count=v),75));
                    row.Children.Add(B(L("Remarcar","Pick again"),()=>Modal(()=>{
                        var points=Dialogs.Points(this,false);if(points.Count==0)return;
                        current.Fixed=true;current.X=points[0].X;current.Y=points[0].Y;Changed(level.IndexOf(current));
                    })));
                }else{
                    var description=T(Text(current.Kind)+"   ·   "+Detail(current));description.MaxWidth=225;
                    description.Margin=new(0,0,12,0);row.Children.Add(description);
                }
                row.Children.Add(Field(L("Intervalo (ms)","Interval (ms)"),Number(draft.Interval,0,604800000,v=>draft.Interval=v),130));
                row.Children.Add(B(L("Aplicar","Apply"),()=>{
                    if(!Valid(row)){Error(this,new InvalidDataException(L("Revise os campos.","Review fields.")));return;}
                    var i=level.IndexOf(current);if(i>=0){level[i]=draft;Changed(i);}
                }));
                properties.Children.Add(row);
            }
        };
        SelectionState();
        panel.Children.Add(actions);
        edit.Children.Add(Section(M==Module.MultiClicker?L("Sequência de cliques","Click sequence"):M==Module.AutoKeyboard?L("Teclas em ordem","Keys in order"):L("Etapas em ordem","Steps in order"),panel));
        if(M!=Module.MultiClicker){
            if(M==Module.MacroStudio){
                void Group(bool loop){
                    var rows=Selection();if(rows.Count==0)return;
                    int index=level.IndexOf(rows[0]);
                    if(rows[^1]!=level[index+rows.Count-1]){Error(this,new InvalidDataException(L("Selecione etapas consecutivas.","Select consecutive steps.")));return;}
                    var group=new Step{Kind=loop?ActionKind.Loop:ActionKind.Group,Count=loop?2:1,Interval=0,Children=rows};
                    level.RemoveRange(index,rows.Count);level.Insert(index,group);
                    try{Format.Validate(P);}catch(Exception e){level.RemoveAt(index);level.InsertRange(index,rows);Error(this,e);return;}
                    Changed(index);
                }
                buttons.Children.Add(B(L("Agrupar","Group"),()=>Group(false)));
                buttons.Children.Add(B(L("Repetir grupo","Repeat group"),()=>Group(true)));
            }
            if(M==Module.MacroStudio)properties.Children.Insert(0,buttons);
        }
        edit.Children.Add(Section(M==Module.MultiClicker?L("Editar ponto selecionado","Edit selected point"):L("Adicionar ou editar etapa","Add or edit step"),properties));
        if(level.Count>0)list.SelectedIndex=0;
        else if(M==Module.MultiClicker)properties.Children.Add(T(L("Marque um ponto para editar as coordenadas.","Mark a point to edit its coordinates."),14,"Muted"));
    }
    private void Enter(Step s) { parents.Push(level); level = s.Children; Build(); }
    private Step? Selected() => (list?.SelectedItem as TimelineRow)?.Step;
    private int Index() => Selected() is { } s ? level.IndexOf(s) : -1;
    private List<Step> Selection() => list!.SelectedItems.Cast<TimelineRow>().OrderBy(r => r.No).Select(r => r.Step).ToList();
    private void Move(int from, int to) { if (from < 0 || to < 0 || to >= level.Count || from == to) return; var s = level[from]; level.RemoveAt(from); level.Insert(to, s); Changed(to); }
    private void EditSelected() { int i = Index(); if (i < 0) return; Modal(() => { var s = Dialogs.Edit(this, level[i]); if (s != null) { level[i] = s; Changed(i); } }); }
    private void Changed(int index) { Reload(); if (list != null && index >= 0 && index < list.Items.Count) { list.SelectedIndex = index; list.ScrollIntoView(list.SelectedItem); list.Focus(); } Refresh();app.Dirty(); }
    private static double Span(Step s) => s.Kind switch
    {
        ActionKind.Click => Math.Max(s.Hold, s.Interval) * (double)s.Count,
        ActionKind.Chord => Math.Max(s.Hold, s.Interval),
        ActionKind.Loop or ActionKind.Group => s.Interval + s.Children.Sum(Span) * (s.Kind == ActionKind.Loop ? s.Count : 1),
        _ => s.Interval
    };
    private void Reload()
    {
        if (list == null) return; double elapsed = 0; int n = 0;
        list.ItemsSource = level.Select(s =>
        {
            var start = elapsed; elapsed += Span(s) / P.Speed; return new TimelineRow(++n,
            start < 86400000 ? TimeSpan.FromMilliseconds(start).ToString(@"hh\:mm\:ss\.fff") : $"{start / 3600000:G4} h", Text(s.Kind), Detail(s), $"{s.Interval:N0} ms", s);
        }).ToList();
    }
}

