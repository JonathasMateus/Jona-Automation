using System.Text.Json;
namespace JonhFlow.Core;

public sealed class Storage(string directory)
{
    public string DirectoryPath { get; } = directory;
    private string SettingsPath => Path.Combine(DirectoryPath, "settings.json");
    private Dictionary<Module, Guid> revisions = [];
    private string? lastIndex;
    private string RevisionPath(Guid id) => Path.Combine(DirectoryPath, "Projects", id.ToString("N") + ".json");
    public string? RecoveryMessage { get; private set; }
    public static T Read<T>(string path)
    {
        using var stream = File.OpenRead(path);
        Format.Require(stream.Length is > 0 and <= Format.MaxBytes);
        using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 40 });
        Format.Require(doc.RootElement.TryGetProperty("Version", out var v) && v.GetInt32() == 1);
        if (typeof(T) == typeof(Project)) Format.Require(doc.RootElement.TryGetProperty("Module", out _) && doc.RootElement.TryGetProperty("Steps", out _));
        var value = doc.Deserialize<T>(Format.Json);
        switch (value)
        {
            case Project p: Format.Validate(p); break;
            case Preferences s: Format.Validate(s); break;
            default: throw new InvalidDataException();
        }
        return value!;
    }
    public static void Write<T>(string path, T value)
    {
        if (value is Project p) Format.Validate(p);
        if (value is Preferences s) Format.Validate(s);
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, value, Format.Json);
                Format.Require(file.Length <= Format.MaxBytes);
                file.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public Preferences Load()
    {
        if (!File.Exists(SettingsPath) && !File.Exists(SettingsPath + ".bak")) return new();
        foreach (var path in new[] { SettingsPath, SettingsPath + ".bak" })
        {
            try
            {
                var prefs = Read<Preferences>(path); revisions = prefs.LocalFiles ?? [];
                if (path == SettingsPath && prefs.LocalFiles != null) lastIndex = JsonSerializer.Serialize(prefs, Format.Json);
                prefs.LocalFiles = null;
                return prefs;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                RecoveryMessage = "Recuperação de configurações / Settings recovery: " + e.Message;
                if (path == SettingsPath && File.Exists(path)) File.Move(path, path + ".damaged-" + Guid.NewGuid().ToString("N"));
            }
        }
        return new();
    }
    public void Activate(Preferences prefs, Module module)
    {
        if (prefs.Projects.ContainsKey(module) || !revisions.TryGetValue(module, out var id)) return;
        try { prefs.Projects[module] = ReadRevision(module, id); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            RecoveryMessage = "Recuperação do projeto / Project recovery: " + e.Message;
            try
            {
                var previous = Read<Preferences>(SettingsPath + ".bak");
                if (previous.LocalFiles?.TryGetValue(module, out var backup) == true && backup != id)
                {
                    prefs.Projects[module] = ReadRevision(module, backup); return;
                }
            }
            catch (Exception backupError) when (backupError is not OutOfMemoryException) { RecoveryMessage += " " + backupError.Message; }
            prefs.Projects[module] = Project.New(module);
        }
    }
    private Project ReadRevision(Module module, Guid id)
    {
        var p = Read<Project>(RevisionPath(id)); Format.Require(p.Module == module); return p;
    }
    public Preferences Bundle(Preferences prefs)
    {
        var result = prefs.Header();
        foreach (var (module, id) in revisions) result.Projects[module] = ReadRevision(module, id);
        foreach (var (module, p) in prefs.Projects) result.Projects[module] = p;
        return result;
    }
    public void Save(Preferences settings, bool replaceAll = false)
    {
        Format.Validate(settings);
        var next = replaceAll ? new Dictionary<Module, Guid>() : new(revisions);
        var staged = new List<Guid>();
        try
        {
            foreach (var (module, p) in settings.Projects)
            {
                var id = Guid.NewGuid(); Write(RevisionPath(id), p); staged.Add(id); next[module] = id;
            }
            var index = settings.Header(); index.LocalFiles = next;
            var json = JsonSerializer.Serialize(index, Format.Json);
            if (json == lastIndex && File.Exists(SettingsPath)) return;
            // Only retire files from a known previous backup, after the new index commits.
            var obsolete = new List<Guid>();
            if (File.Exists(SettingsPath + ".bak"))
            {
                try { obsolete.AddRange(Read<Preferences>(SettingsPath + ".bak").LocalFiles?.Values.AsEnumerable() ?? []); }
                catch (Exception e) when (e is not OutOfMemoryException) { /* Preserve unreadable backups' project files. */ }
            }
            Write(SettingsPath, index);
            staged.Clear();
            foreach (var id in obsolete.Except(next.Values).Except(revisions.Values)) TryRemove(id);
            revisions = next; lastIndex = json;
        }
        finally { foreach (var id in staged) TryRemove(id); }
    }
    private void TryRemove(Guid id)
    {
        try { File.Delete(RevisionPath(id)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

