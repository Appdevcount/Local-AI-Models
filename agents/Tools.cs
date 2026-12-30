using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;

namespace LocalAgents;

/// <summary>
/// The tools every mode uses. They can only read, and only files directly inside the folder.
/// To add a tool: write a method with [Description] attributes, then add one line to All().
/// </summary>
public sealed class Tools(string folder)
{
    private const int MaxFileChars = 4000;  // keeps one file from filling the context window

    private readonly DirectoryInfo _folder = new(Path.GetFullPath(folder));

    public IReadOnlyList<AIFunction> All() =>
    [
        AIFunctionFactory.Create(Calculate, "calculator"),
        AIFunctionFactory.Create(GetCurrentDate, "get_current_date"),
        AIFunctionFactory.Create(ListFiles, "list_files"),
        AIFunctionFactory.Create(ReadFile, "read_file"),
    ];

    [Description("Do arithmetic. Use it for every calculation.")]
    private static string Calculate(
        [Description("Arithmetic only, for example (12+30)*4")] string expression)
    {
        try
        {
            return Calculator.Evaluate(expression).ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception error) when (error is FormatException or ArithmeticException)
        {
            return $"Error: {error.Message}";
        }
    }

    [Description("Get today's date and time.")]
    private static string GetCurrentDate() =>
        DateTime.Now.ToString("yyyy-MM-dd (dddd), HH:mm", CultureInfo.InvariantCulture);

    [Description("List the files in the user's folder.")]
    private string ListFiles()
    {
        var names = Files().Select(f => f.Name).Order(StringComparer.Ordinal).ToList();
        return names.Count == 0 ? "The folder is empty." : string.Join('\n', names);
    }

    [Description("Read one text file from the user's folder.")]
    private string ReadFile([Description("File name, for example notes.txt")] string name)
    {
        // Only a name that matches a real file in the folder is opened, so paths
        // such as ..\secret.txt or C:\secret.txt can never leave it.
        var file = Files().FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (file is null)
            return $"Error: no file called {name}. Files here:\n{ListFiles()}";

        using var reader = file.OpenText();
        var buffer = new char[MaxFileChars + 1];
        var length = reader.ReadBlock(buffer);
        return length > MaxFileChars
            ? new string(buffer, 0, MaxFileChars) + "\n[file cut off here]"
            : new string(buffer, 0, length);
    }

    // Links are skipped, because they can point outside the folder.
    private IEnumerable<FileInfo> Files() => _folder.EnumerateFiles().Where(f => f.LinkTarget is null);
}
