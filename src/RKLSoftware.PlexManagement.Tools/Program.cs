namespace RKLSoftware.PlexManagement.Tools;

internal static class Program
{
    public static Task<int> Main(string[] args) => OperatorTool.RunAsync(args);
}
