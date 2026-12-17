using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using JonhFlow.Core;
using JonhFlow.Windows;
using static JonhFlow.Ui.Labels;
using static JonhFlow.Ui.Kit;
namespace JonhFlow.Ui;

internal sealed partial class ToolWindow
{
    private Module settingsModule = Module.AutoClicker;
    private void ApplyPreferences()
    {
        Theme(app.Prefs); Topmost = app.Prefs.Topmost; app.Dirty(); Build();
    }
    private void Settings()
    {
        var prefs = app.Prefs;
        var language = Select(new[] { "pt-BR", "en" }, prefs.Language, v => v == "en" ? "English" : "Português (Brasil)", v => { prefs.Language = v; ApplyPreferences(); });
        var theme = Select(new[] { false, true }, prefs.Light, v => v ? L("Claro", "Light") : L("Escuro", "Dark"), v => { prefs.Light = v; ApplyPreferences(); });
        edit.Children.Add(Section(L("Aparência","Appearance"),Row(Field(L("Tema","Theme"),theme,140),Field(L("Idioma","Language"),language,180),
            Check(L("Modo compacto","Compact mode"),prefs.Compact,v=>{prefs.Compact=v;ApplyPreferences();}))));
        edit.Children.Add(Section(L("Comportamento da janela","Window behavior"),Row(
            Check(L("Sempre visível","Always on top"),prefs.Topmost,v=>{Topmost=prefs.Topmost=v;app.Dirty();}),
            Check(L("Minimizar para a bandeja","Minimize to tray"),prefs.Tray,v=>{prefs.Tray=v;app.Dirty();}))));
        var shortcuts=Stack();
        var bindings=Stack();bindings.Visibility=Visibility.Collapsed;
        var module=Select(Enum.GetValues<Module>().Where(m=>m!=Module.Settings),settingsModule,Labels.Name,m=>{settingsModule=m;Build();});
        shortcuts.Children.Add(Equal(module,B(L("Editar atalhos","Edit shortcuts"),()=>bindings.Visibility=bindings.IsVisible?Visibility.Collapsed:Visibility.Visible)));
        shortcuts.Children.Add(bindings);
        foreach (var (cmd, binding) in prefs.Bindings(settingsModule))
        {
            var row = new DockPanel(); var key = B(Shortcut(binding), () => Modal(() =>
            {
                var b = Dialogs.Key(this); if (b == null) return;
                var candidate = prefs.Bindings(settingsModule); candidate[cmd] = b;
                foreach(var pair in candidate) if(pair.Key!=cmd && pair.Value==b) throw new InvalidDataException(L("Atalho em uso por ","Shortcut in use by ")+Text(pair.Key));
                using (var probe = new Hotkeys(new WindowInteropHelper(this).Handle, _ => { })) probe.Bind(candidate);
                prefs.Shortcuts[settingsModule] = candidate; app.Dirty(); Build();
            })); key.ToolTip=L("Clique para definir uma nova combinação","Click to set a new shortcut"); key.MinWidth = 165; DockPanel.SetDock(key, Dock.Right); row.Children.Add(key); row.Children.Add(T(Text(cmd))); bindings.Children.Add(row);
        }
        edit.Children.Add(Section(L("Atalhos por ferramenta","Tool shortcuts"),shortcuts));
        edit.Children.Add(Section(L("Dados e recuperação","Data and recovery"),Equal(B(L("Exportar", "Export settings"), () => Modal(() =>
        {
            if (FilePath(true, "Jona-Automation-settings", true) is { } p) Storage.Write(p, app.Files.Bundle(prefs));
        })),
            B(L("Importar", "Import settings"), () => Modal(() =>
            {
                if (FilePath(false, "", true) is not { } p) return; var incoming = Storage.Read<Preferences>(p);
                Format.Require(incoming.LocalFiles == null);
                if (Confirm(this, L("Aplicar as configurações e sequências do arquivo?", "Apply the settings and sequences in this file?"))) { app.ReplacePreferences(incoming); ApplyPreferences(); }
            })), B(L("Restaurar padrões", "Restore defaults"), () =>
            {
                if (Confirm(this, L("Restaurar configurações e sequências locais aos padrões?", "Reset local preferences and sequences to defaults?")))
                {
                    app.ReplacePreferences(new()); ApplyPreferences();
                }
            }))));
    }
}

