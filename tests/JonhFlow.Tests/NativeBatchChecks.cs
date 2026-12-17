using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using JonhFlow;
using JonhFlow.Core;
using JonhFlow.Windows;

internal sealed class NativeBatchChecks(App app,string directory,nint receiver)
{
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint hwnd,ref Native.Point point);
    private sealed record Event(long Time,long Tag,int Message,long Word,int X,int Y)
    {
        public bool Mouse=>Message>=0x200;
        public string Key=>$"{Word}{(Message is 0x100 or 0x104 ? "+" : "-")}";
    }
    private Event[] Events()
    {
        using var file=new FileStream(Path.Combine(directory,"messages.txt"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        using var reader=new StreamReader(file);
        return reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries)
            .Select(s=>s.Trim().Split(' ')).Where(s=>s.Length==6)
            .Select(s=>new Event(long.Parse(s[0]),long.Parse(s[1]),int.Parse(s[2]),long.Parse(s[3]),int.Parse(s[4]),int.Parse(s[5]))).ToArray();
    }
    private int baseline;
    private Event[] Output()=>Events().Skip(baseline).Where(e=>e.Tag==(long)Native.Marker).ToArray();
    private void Log(string line)=>File.AppendAllText(Path.Combine(directory,"results.txt"),line+Environment.NewLine);
    private static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    private static async Task Wait(Func<bool> ready,string why,int ms=3000)
    {
        var sw=Stopwatch.StartNew();
        while(!ready()){if(sw.ElapsedMilliseconds>=ms)throw new TimeoutException(why);await Task.Delay(12);}
    }
    private async Task Target()
    {
        SetForegroundWindow(receiver);
        await Wait(()=>Native.GetForegroundWindow()==receiver,"Receptor sem foco",1000);
    }
    private Native.Point Point(int x,int y)
    {
        var p=new Native.Point{X=x,Y=y};Check(ClientToScreen(receiver,ref p),"ClientToScreen");
        Check(Native.WindowFromPoint(p)==receiver,"Ponto fora do receptor");return p;
    }
    private static void Key(int vk,bool down)=>Native.Send(new Native.Input{
        Type=1,Data=new(){Key=new(){Vk=(ushort)vk,Flags=down?0u:2u,Extra=InputReceiver.Stimulus}}});
    private void Shortcut(params int[] keys)
    {
        Check(Native.GetForegroundWindow()==receiver,"Foco mudou antes do estímulo");
        foreach(var vk in keys)Key(vk,true);
        foreach(var vk in keys.Reverse())Key(vk,false);
    }
    private ToolViewModel Model=>(ToolViewModel)app.Tool!.DataContext;
    private async Task Open(Project plan)
    {
        app.Prefs.Projects[plan.Module]=plan;app.Open(plan.Module);await Target();
        baseline=Events().Length;
    }
    private async Task CloseTool()
    {
        if(app.Tool==null)return;
        await Model.Engine.StopAsync();app.Tool.Close();
        await Wait(()=>app.Tool==null,"Retorno à central");
    }
    private static Project Plan(Module m,params Step[] steps)=>new(){Module=m,End=EndMode.Count,Count=1,StartDelay=65,Steps=[..steps]};
    private Step Click(int x,int y,PointerButton button=PointerButton.Left)
    {
        var p=Point(x,y);return new(){Kind=ActionKind.Click,Fixed=true,X=p.X,Y=p.Y,Button=button,Interval=22};
    }
    private static Step Chord(params int[] keys)=>new(){Kind=ActionKind.Chord,Keys=[..keys],Hold=18,Interval=30};
    private async Task<Event[]> Complete(Project plan,int count)
    {
        await Open(plan);Shortcut(117);
        await Wait(()=>Output().Length>=count,$"Aguardando {count} mensagens; módulo {plan.Module}");
        await Wait(()=>!Model.Engine.Active,"Motor ainda ativo");await Task.Delay(65);
        Check(Model.Engine.Failure==null,Model.Engine.Failure?.Message??"Falha do motor");
        var events=Output();Check(events.Length==count,$"Mensagens esperadas {count}; recebidas {events.Length}");return events;
    }
    private static void Released()
    {
        foreach(int vk in new[]{1,2,4,5,6,16,17,65,66,90,117,118,123})
            Check(Native.GetAsyncKeyState(vk)>=0,$"Entrada mantida: VK {vk}");
    }
    private async Task Buttons()
    {
        var buttons=Enum.GetValues<PointerButton>();var x=60;
        var steps=buttons.Select(b=>Click(x+=35,110,b)).ToArray();
        var e=await Complete(Plan(Module.MultiClicker,steps),10);
        int[] messages=[0x201,0x202,0x204,0x205,0x207,0x208,0x20B,0x20C,0x20B,0x20C];
        Check(e.Select(i=>i.Message).SequenceEqual(messages),"Ordem dos cinco botões");
        for(int i=0;i<10;i++){
            Check(e[i].X==95+35*(i/2)&&e[i].Y==110,"Coordenada na sequência");
            if(i>=6)Check((e[i].Word>>16)==1+(i-6)/2,"X1/X2");
        }
    }
    private async Task Double()
    {
        var p=Plan(Module.AutoClicker,Click(330,70));p.ClickMode=ClickMode.Double;
        var e=await Complete(p,4);
        Check(e.Select(v=>v.Message).SequenceEqual(new[]{0x201,0x202,0x203,0x202}),"WM_LBUTTONDBLCLK ausente");
    }
    private async Task Hold()
    {
        var s=Click(385,175);s.Hold=180;s.Interval=250;
        var p=Plan(Module.AutoClicker,s);p.ClickMode=ClickMode.Hold;p.Count=2;
        var e=await Complete(p,4);
        for(int i=0;i<4;i+=2)Check(e[i].Message is 0x201 or 0x203 && e[i+1].Message==0x202&&e[i+1].Time-e[i].Time>=150,"Duração de pressionamento");
        Log($"MEASURE hold_ms={e[1].Time-e[0].Time},{e[3].Time-e[2].Time}");
    }
    private async Task Keys()
    {
        var e=await Complete(Plan(Module.AutoKeyboard,Chord(65),Chord(17,66)),6);
        Check(e.Select(v=>v.Key).SequenceEqual(new[]{"65+","65-","17+","66+","66-","17-"}),"Pares de tecla/combinação");
    }
    private async Task Stop(bool emergency)
    {
        var p=Point(360,245);
        await Open(Plan(Module.MacroStudio,new(){Kind=ActionKind.MouseDown,Fixed=true,X=p.X,Y=p.Y,Interval=10},
            new(){Kind=ActionKind.KeyDown,Keys=[65],Interval=10},new(){Kind=ActionKind.Delay,Interval=6000}));
        Shortcut(117);await Wait(()=>Output().Length>=2,"Entradas mantidas não chegaram");
        Check(Native.GetAsyncKeyState(1)<0&&Native.GetAsyncKeyState(65)<0,"Down ausente no Windows");
        var sw=Stopwatch.StartNew();if(emergency)Shortcut(17,16,123);else Shortcut(117);
        await Wait(()=>!Model.Engine.Active&&Output().Length>=4,"Liberações após comando",1500);
        var e=Output();Check(e.Length==4&&e[0].Message is 0x201 or 0x203 &&e[1].Key=="65+"&&e[2].Key=="65-"&&e[3].Message==0x202,"Ordem da limpeza");
        Log($"MEASURE {(emergency?"emergency":"stop")}_ms={sw.ElapsedMilliseconds}");
    }
    private async Task Isolation()
    {
        await Target();baseline=Events().Length;Shortcut(117);
        await Wait(()=>Events().Skip(baseline).Any(e=>e.Tag==InputReceiver.Stimulus&&e.Key=="117+"),"F6 não chegou na central");
        Check(app.Tool==null&&Output().Length==0,"Central iniciou automação");
        await Complete(Plan(Module.AutoClicker,Click(95,290)),2);
        var first=Model;await CloseTool();
        await Complete(Plan(Module.AutoKeyboard,Chord(66)),2);
        Check(first.Engine.Actions==1&&Model.Engine.Actions==1&&Model.Module==Module.AutoKeyboard,"Módulos ativos incorretos");
    }
    private async Task SelfTrigger()
    {
        var e=await Complete(Plan(Module.MacroStudio,Chord(117),Chord(118),Chord(17,16,123),Chord(90)),12);
        Check(e.Select(v=>v.Key).SequenceEqual(new[]{"117+","117-","118+","118-","17+","16+","123+","123-","16-","17-","90+","90-"}),"Autodisparo / sequência interrompida");
        Check(Model.Engine.Actions==4&&Model.Module==Module.MacroStudio,"Estado final do Studio");
    }
    public static int Run(string dir)
    {
        var app=new App{Files=new Storage(Path.Combine(dir,"settings"))};app.InitializeComponent();
        int result=1;
        app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(async ()=>{
            var batch=new NativeBatchChecks(app,dir,(nint)long.Parse(File.ReadAllText(Path.Combine(dir,"ready"))));
            (string Name,Func<Task> Run)[] cases=[("buttons",batch.Buttons),("double",batch.Double),("hold",batch.Hold),("keys",batch.Keys),
                ("stop",()=>batch.Stop(false)),("emergency",()=>batch.Stop(true)),("isolation",batch.Isolation),("self-trigger",batch.SelfTrigger)];
            string[]? selected=Environment.GetEnvironmentVariable("JONHFLOW_NATIVE_CASES")?.Split(',');
            int failed=0,total=0;
            try{
                foreach(var item in cases){
                    if(selected!=null&&!selected.Contains(item.Name))continue;total++;
                    try{await batch.Target();await item.Run();Released();batch.Log("PASS "+item.Name);}
                    catch(Exception e){failed++;batch.Log($"FAIL {item.Name}: {e.Message}; output={string.Join(',',batch.Output().Select(v=>v.Mouse?v.Message.ToString("X"):v.Key))}");}
                    finally{await batch.CloseTool();}
                }
                if(failed==0&&total>0){batch.Log("PASS batch");result=0;}
            }catch(Exception e){batch.Log("FAIL batch: "+e.Message);}
            finally{app.Shutdown();}
        }));
        app.Run();return result;
    }
}
