using System.Runtime.InteropServices;
using JonhFlow.Windows;
using Forms=System.Windows.Forms;

internal sealed class InputReceiver(string directory,StreamWriter log) : Forms.Form
{
    internal const uint Stimulus=0x4A465453;
    [DllImport("user32.dll")] private static extern int GetMessageTime();
    protected override Forms.CreateParams CreateParams {
        get { var p=base.CreateParams;p.ClassStyle|=8;return p; } // CS_DBLCLKS
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        File.WriteAllText(Path.Combine(directory,"ready"),Handle.ToInt64().ToString());
    }
    protected override void WndProc(ref Forms.Message msg)
    {
        int m=msg.Msg;
        if(m is 0x100 or 0x101 or 0x104 or 0x105 or >=0x201 and <=0x209 or >=0x20B and <=0x20D){
            nuint tag=Native.GetMessageExtraInfo();
            if(tag==Native.Marker||tag==Stimulus){
                long w=msg.WParam.ToInt64(), l=msg.LParam.ToInt64();
                // Exactly the queued window message, stamp, VK/button and client point.
                log.WriteLine($"{GetMessageTime()} {tag} {m} {w} {(short)l} {(short)(l>>16)}");
            }
        }
        base.WndProc(ref msg);
    }
    public static int Run(string dir)
    {
        using var stream=new FileStream(Path.Combine(dir,"messages.txt"),FileMode.CreateNew,FileAccess.Write,FileShare.ReadWrite);
        using var log=new StreamWriter(stream){AutoFlush=true};
        using var receiver=new InputReceiver(dir,log){
            Text="JonhFlow · Receptor de testes",FormBorderStyle=Forms.FormBorderStyle.None,
            StartPosition=Forms.FormStartPosition.Manual,Bounds=new System.Drawing.Rectangle(16,16,520,400),
            TopMost=true,BackColor=System.Drawing.Color.SteelBlue
        };
        Forms.Application.Run(receiver);return 0;
    }
}
