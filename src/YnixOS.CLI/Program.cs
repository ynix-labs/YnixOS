using System.Text.Json;
using YnixOS.Engine;

var argsList = args.ToList();
var json = new JsonSerializerOptions { WriteIndented = true };
if (argsList.Count == 0 || argsList[0] is "help" or "--help" or "-h")
{
    Console.WriteLine("YnixOS Builder CLI\n  tools\n  inspect <source.iso>\n  profile validate <profile.json>\n  dry-run <profile.json> <source.iso> <output.iso>");
    return;
}
try
{
    switch (argsList[0].ToLowerInvariant())
    {
        case "tools": Console.WriteLine(JsonSerializer.Serialize(ToolDetector.Detect(), json)); break;
        case "inspect" when argsList.Count == 2: Console.WriteLine(JsonSerializer.Serialize(await new ImageInspector().InspectAsync(argsList[1]), json)); break;
        case "profile" when argsList.Count == 3 && argsList[1] == "validate":
            var loaded = await new ProfileService().LoadAsync(argsList[2]);
            Console.WriteLine(JsonSerializer.Serialize(new { loaded.Profile, loaded.Issues }, json));
            if (loaded.Profile is null || loaded.Issues.Count > 0) Environment.ExitCode = 2;
            break;
        case "dry-run" when argsList.Count == 4:
            var p = await new ProfileService().LoadAsync(argsList[1]);
            if (p.Profile is null || p.Issues.Count > 0) { Console.WriteLine(JsonSerializer.Serialize(p.Issues, json)); Environment.ExitCode = 2; break; }
            var report = new DryRunService().Plan(p.Profile, argsList[2], argsList[3]); Console.WriteLine(JsonSerializer.Serialize(report, json)); if (!report.CanProceed) Environment.ExitCode = 2; break;
        default: Console.Error.WriteLine("Invalid command. Run 'help'."); Environment.ExitCode = 2; break;
    }
}
catch (Exception ex) { Console.Error.WriteLine($"Operation failed: {ex.Message}"); Environment.ExitCode = 1; }
