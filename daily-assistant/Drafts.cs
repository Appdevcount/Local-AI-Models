namespace DailyAssistant;

/// <summary>Saves drafts on this PC. Nothing is ever sent anywhere.</summary>
public static class Drafts
{
    /// <summary>Saves a draft. An earlier one is kept, in case you had edited it.</summary>
    public static string Save(string name, string draft)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Config.Folder, "drafts"));
        var path = Path.Combine(folder.FullName, name + ".md");
        var text = draft.Trim() + Environment.NewLine;
        if (File.Exists(path) && File.ReadAllText(path) != text)
            File.Copy(path, Path.Combine(folder.FullName, name + ".previous.md"), overwrite: true);
        File.WriteAllText(path, text);
        return path;
    }
}
