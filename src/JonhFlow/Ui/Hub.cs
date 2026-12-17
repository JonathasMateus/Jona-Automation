using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using JonhFlow.Core;
using static JonhFlow.Ui.Kit;
using static JonhFlow.Ui.Labels;
namespace JonhFlow.Ui;

internal sealed class Hub : Window
{
    readonly App app;
    Module? last;
    public Hub(App app)
    {
        this.app=app;
        Title="Jona Automation";
        Fit(this,1140,884);
        Brand(this);
        Topmost=app.Prefs.Topmost;
        StateChanged+=(_,_)=>app.Minimized(this);
        Closed+=(_,_)=>{app.Save();app.Shutdown();};
        Rebuild();
    }
    public void Rebuild()
    {
        bool light=app.Prefs.Light;
        var shell=new DockPanel{Background=light?Brush("Base"):Paint("#0B1018")};
        var head=new DockPanel{Margin=new(28,7,28,7)};
        head.Children.Add(Identity(true));
        var local=T(L("●  Modo local","●  Local mode"),14,"Muted",true);
        local.HorizontalAlignment=HorizontalAlignment.Right;
        head.Children.Add(local);
        var bar=new Border{Child=head,Background=light?Brush("Panel"):Paint("#101722"),BorderThickness=new(0,0,0,1),BorderBrush=Brush("Line")};
        DockPanel.SetDock(bar,Dock.Top);shell.Children.Add(bar);
        var body=Stack(T(L("Centro de automação","Automation hub"),29,"Ink",true),
            T(L("Escolha o que você quer fazer. Abrir uma ferramenta não inicia nenhuma ação.","Choose a task. Opening a tool starts no action."),15,"Muted"));
        body.Margin=new(26,16,26,14);
        var grid=new Grid{Margin=new(-7,13,-7,9)};
        body.Children.Add(grid);
        string[] cta=English?["Configure clicks","Mark points","Create sequence","Open recorder","Open editor","Adjust preferences"]:
            ["Configurar cliques","Marcar pontos","Criar sequência","Abrir gravador","Abrir editor","Ajustar preferências"];
        string[] tiles=["#1C2D42","#282942","#1B333A","#2C2836","#2C2F32","#232F40"];
        var cards=new List<Button>();
        foreach(var m in Enum.GetValues<Module>())
        {
            int i=(int)m;
            var accent=Tone(m,light);
            var action=T(cta[i]+"  →",15,"Ink",true);action.Foreground=accent;
            var art=Artwork(m,accent);
            var name=T(Labels.Name(m),19,"Ink",true);name.Margin=new(0,4,0,4);
            var detail=T(Description(m),15,"Muted");detail.Margin=new(0,0,0,8);
            var copy=Stack(name,detail);
            var content=new DockPanel();
            var card=new Button{Content=content,HorizontalContentAlignment=HorizontalAlignment.Stretch,
                Padding=new(18,11,18,15),Margin=new(7),BorderBrush=new SolidColorBrush(accent.Color){Opacity=.44},
                Background=light?Brush("Panel"):Paint(tiles[i]),MinHeight=i==5?94:216};
            void Arrange(bool wide){
                content.Children.Clear();
                DockPanel.SetDock(art,wide?Dock.Left:Dock.Top);
                art.Margin=wide?new(0,0,18,0):new(0);
                DockPanel.SetDock(action,wide?Dock.Right:Dock.Bottom);
                content.Children.Add(art);content.Children.Add(action);content.Children.Add(copy);
            }
            Arrange(false);
            if(i==5)card.SizeChanged+=(_,_)=>Arrange(card.ActualWidth>685);
            card.Click+=(_,_)=>{last=m;app.Open(m);};
            System.Windows.Automation.AutomationProperties.SetName(card,Labels.Name(m));
            cards.Add(card);grid.Children.Add(card);
            if(last==m)card.Loaded+=(_,_)=>card.Focus();
        }
        int columns=0;
        void Layout(){
            int n=body.ActualWidth>=930?4:body.ActualWidth>=550?2:1;
            if(columns==n)return;
            columns=n;grid.ColumnDefinitions.Clear();grid.RowDefinitions.Clear();
            for(int i=0;i<n;i++)grid.ColumnDefinitions.Add(new());
            int col=0,row=0;
            for(int i=0;i<6;i++){
                int span=i==5?n:n==4 && i is 0 or 3 or 4?2:n==2 && i==0?2:1;
                if(col==0)grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
                Grid.SetRow(cards[i],row);Grid.SetColumn(cards[i],col);Grid.SetColumnSpan(cards[i],span);
                col+=span;if(col==n){col=0;row++;}
            }
        }
        body.SizeChanged+=(_,_)=>Layout();
        var foot=new DockPanel();foot.Children.Add(T("JONA Automation  /  2.0",13,"Muted",true));
        var idle=T(L("Nenhuma automação em execução","No automation running"),13,"Muted");
        idle.HorizontalAlignment=HorizontalAlignment.Right;foot.Children.Add(idle);body.Children.Add(foot);
        shell.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Content=shell;
    }
}
