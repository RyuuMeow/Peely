using System.Text;
using System.Text.Json;

namespace Peely;

public sealed class Paper
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public string? Theme { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public Look? LastLook { get; set; }
    public double LastSize { get; set; } = 22;
}
public record Transfer(Paper Paper, string Entry, bool Undo);
public sealed class State
{
    public List<Paper> Notes { get; set; } = new();
    public string Theme { get; set; } = "butter";
    public int ThemeRevision { get; set; }
    public bool AlwaysOnTop { get; set; }
    public string Size { get; set; } = "Auto";
    public Transfer? Pending { get; set; }
}
public sealed class Store
{
    const string ArchiveHeading = "# Peely archive\n";
    public string Root { get; }
    public string Archive => Path.Combine(Root, "archive.md");
    public string Themes => Path.Combine(Root, "themes.toml");
    string StateFile => Path.Combine(Root, "state.json");
    public State Data { get; }
    public Store(string root)
    {
        Root = root;
        Directory.CreateDirectory(root);
        if (!File.Exists(Themes)) File.WriteAllText(Themes, Palette.Starter);
        else
        {
            var current = File.ReadAllText(Themes).ReplaceLineEndings("\n").TrimEnd();
            // Upgrade only the byte-equivalent original starter file.
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(current)));
            if (hash == "A2056E6D0E8F459CA242C2B08F639B5FFD86ABDD1F22B9680A9DCB222175A844") Replace(Themes, Palette.Starter);
        }
        if (!File.Exists(Archive)) File.WriteAllText(Archive, ArchiveHeading);
        Data = File.Exists(StateFile) ? JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile)) ?? throw new InvalidDataException(StateFile) : new();
        if (Data.ThemeRevision < 1)
        {
            var current = File.ReadAllText(Themes);
            string? upgraded;
            try { upgraded = Palette.AddMissingDarkThemes(current); }
            catch (Exception) { upgraded = null; } // Keep a user-edited invalid TOML file available for correction.
            if (upgraded != null)
            {
                if (current != upgraded) Replace(Themes, upgraded);
                Data.ThemeRevision = 1; Save();
            }
        }
        Data.Size = Data.Size switch { "\u81ea\u52d5" => "Auto", "\u5c0f" => "Small", "\u4e2d" => "Medium", "\u5927" => "Large", _ => Data.Size };
        Recover();
    }
    internal static void Replace(string path, string content)
    {
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(Encoding.UTF8.GetBytes(content));
            stream.Flush(true);
        }
        File.Move(temp, path, true);
    }
    public void Save() => Replace(StateFile, JsonSerializer.Serialize(Data));
    public Transfer Tear(Paper p)
    {
        Recover();
        var metadata = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new Paper { Id = p.Id, Theme = p.Theme, X = p.X, Y = p.Y, LastLook = p.LastLook, LastSize = p.LastSize }));
        var entry = $"\n<!-- peely:{Guid.NewGuid():N} -->\n<!-- layout:{metadata} -->\n## {DateTime.Now:yyyy-MM-dd HH:mm}\n\n{p.Text}\n";
        var transfer = new Transfer(p, entry, false);
        Commit(transfer);
        return transfer;
    }
    public IEnumerable<Transfer> Recent(int limit)
    {
        var log = File.ReadAllText(Archive);
        var markers = System.Text.RegularExpressions.Regex.Matches(log, @"\r?\n<!-- peely:[0-9a-fA-F]{32} -->\r?\n");
        for (int i = markers.Count - 1; i >= Math.Max(0, markers.Count - limit); i--)
        {
            int end = i + 1 < markers.Count ? markers[i + 1].Index : log.Length;
            var entry = log[markers[i].Index..end];
            var parts = System.Text.RegularExpressions.Regex.Match(entry, @"\A\r?\n<!-- peely:([0-9a-fA-F]{32}) -->\r?\n(?:<!-- layout:([A-Za-z0-9+/=]+) -->\r?\n)?## [^\n]+\n\r?\n([\s\S]*)\r?\n\z");
            if (!parts.Success) continue;
            var p = new Paper { Id = Guid.Parse(parts.Groups[1].Value), X = 80, Y = 80 };
            if (parts.Groups[2].Success)
            {
                try { p = JsonSerializer.Deserialize<Paper>(Convert.FromBase64String(parts.Groups[2].Value)) ?? p; }
                catch (FormatException) { }
                catch (JsonException) { }
            }
            p.Text = parts.Groups[3].Value;
            yield return new Transfer(p, entry, true);
        }
    }
    public void ClearArchive()
    {
        Recover();
        Replace(Archive, ArchiveHeading);
    }
    public void Restore(Transfer transfer)
    {
        Recover();
        if (!File.ReadAllText(Archive).Contains(transfer.Entry, StringComparison.Ordinal))
            throw new IOException("This archive entry has changed. Reopen the Archive menu.");
        Commit(transfer with { Undo = true });
    }
    void Commit(Transfer t)
    {
        Data.Pending = t;
        try { Save(); } catch { Data.Pending = null; throw; }
        try { Recover(); }
        catch
        {
            // The archive operation failed before the in-memory transition.
            // Cancel that intent so a later restart preserves the visible paper.
            if (Data.Pending == t && Data.Notes.Any(p => p.Id == t.Paper.Id) == !t.Undo)
            {
                Data.Pending = null;
                Save();
            }
            throw;
        }
    }
    public void Recover()
    {
        if (Data.Pending is not { } t) return;
        var log = File.ReadAllText(Archive);
        var exists = log.Contains(t.Entry, StringComparison.Ordinal);
        if (t.Undo && exists) Replace(Archive, log.Replace(t.Entry, "", StringComparison.Ordinal));
        if (!t.Undo && !exists) Replace(Archive, log + t.Entry);
        Data.Notes.RemoveAll(p => p.Id == t.Paper.Id);
        if (t.Undo) Data.Notes.Add(t.Paper);
        Data.Pending = null;
        try { Save(); } catch { Data.Pending = t; throw; }
    }
}
