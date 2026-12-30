// Added to a program by UseAgentUi.props. It runs before the program's own first line.
using System.Runtime.CompilerServices;

internal static class AgentUiAutoStyle
{
    [ModuleInitializer]
    internal static void Apply() => AgentUi.ConsoleStyle.Apply();
}
