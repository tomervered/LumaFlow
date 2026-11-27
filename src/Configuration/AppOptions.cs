using System.Reflection;

namespace LumaFlow.Configuration;

public sealed record AppOptions(int Port, bool LanEnabled, bool DiagnosticsOnly)
{
    public const int DefaultPort = 5278;
    public static string Version => typeof(AppOptions).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unknown";
    public string ListenUrl => $"http://{(LanEnabled ? "0.0.0.0" : "127.0.0.1")}:{Port}";

    public static string DataDirectory(string[] args) => Argument(args, "--data-directory") ?? Settings.DirectoryPath;

    public static AppOptions Resolve(string[] args, Settings settings)
    {
        var port = settings.Port;
        if (Argument(args, "--port") is string value && !int.TryParse(value, out port))
            throw new ArgumentException("Port must be a number.");
        if (port is < 1024 or > 65535)
            throw new ArgumentException("Choose a port between 1024 and 65535.");
        var lan = settings.LanEnabled;
        if (Argument(args, "--lan-enabled") is string enabled && !bool.TryParse(enabled, out lan))
            throw new ArgumentException("LAN access must be true or false.");
        var diagnostics = args.Contains("--diagnostics-only");
        settings.Port = port;
        settings.LanEnabled = lan;
        return new(port, diagnostics ? false : lan, diagnostics);
    }

    private static string? Argument(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        if (index < 0)
            return null;
        if (index + 1 >= args.Length || args[index + 1].StartsWith("--"))
            throw new ArgumentException($"{name} requires a value.");
        return args[index + 1];
    }
}
