using System.Diagnostics;

Console.Write("Migration name: ");
var name = Console.ReadLine()?.Trim();

if (string.IsNullOrWhiteSpace(name))
{
    Console.WriteLine("Migration name is required.");
    return;
}

// Find repository root.
var directory = new DirectoryInfo(AppContext.BaseDirectory);

while (directory != null && !File.Exists(Path.Combine(directory.FullName, "EventRelay.slnx")))
{
    directory = directory.Parent;
}

if (directory is null)
    throw new InvalidOperationException("Solution not found.");

var root = directory.FullName;
var project = Path.Combine(root, "services/ControlPlaneService/src/EventRelay.ControlPlaneService.Infrastructure");
var startup = Path.Combine(root, "services/ControlPlaneService/src/EventRelay.ControlPlaneService.Api");

var info = new ProcessStartInfo(GetDotnetPath())
{
    WorkingDirectory = root,
    UseShellExecute = false
};

foreach (var argument in new[]
{
    "ef", "migrations", "add", name,
    "--project", project,
    "--startup-project", startup,
    "--context", "ControlPlaneDbContext",
    "--output-dir", "Persistence/Migrations"
})
{
    info.ArgumentList.Add(argument);
}

const string connectionStringKey = "ConnectionStrings__ProjectDatabase";

if (!info.Environment.TryGetValue(connectionStringKey, out var connectionString) || string.IsNullOrWhiteSpace(connectionString))
{
    info.Environment[connectionStringKey] = "Host=localhost;Database=unused;Username=dummy;Password=dummy";
}
using var process = Process.Start(info) ?? throw new InvalidOperationException("Failed to start dotnet.");

await process.WaitForExitAsync();

Console.WriteLine(
    process.ExitCode == 0
        ? "Migration generated successfully."
        : $"Migration failed: {process.ExitCode}");

Console.WriteLine("Press Enter to exit.");
Console.ReadLine();

#region Helper Methods

static string GetDotnetPath()
{
    var hostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");

    if (!string.IsNullOrWhiteSpace(hostPath) && Path.IsPathFullyQualified(hostPath) && File.Exists(hostPath))
    {
        return hostPath;
    }

    var runtimeDirectory = new DirectoryInfo(
        System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory());

    var dotnetDirectory = runtimeDirectory.Parent?.Parent?.Parent
        ?? throw new InvalidOperationException("Unable to locate the .NET installation directory.");

    var executableName = OperatingSystem.IsWindows()
        ? "dotnet.exe"
        : "dotnet";

    var dotnetPath = Path.Combine(dotnetDirectory.FullName, executableName);

    if (!File.Exists(dotnetPath))
        throw new FileNotFoundException("Unable to locate the .NET executable.", dotnetPath);

    return dotnetPath;
}

#endregion Helper Methods
