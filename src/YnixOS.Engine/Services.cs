using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using YnixOS.Core;

namespace YnixOS.Engine;

public sealed class ProfileService
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };
    public async Task<(CustomizationProfile? Profile, IReadOnlyList<ValidationIssue> Issues)> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full)) return (null, [new("profile.missing", "Profile file was not found.")]);
        try { var p = await JsonSerializer.DeserializeAsync<CustomizationProfile>(File.OpenRead(full), Options, cancellationToken); return (p, ProfileValidator.Validate(p)); }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return (null, [new("profile.read", ex.Message)]); }
    }
}

public sealed class ImageInspector
{
    public async Task<ImageInfo> InspectAsync(string path, CancellationToken cancellationToken = default)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full)) throw new FileNotFoundException("Source ISO was not found.", full);
        await using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true);
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
        var bytes = new byte[1024 * 1024]; stream.Position = 0; var read = await stream.ReadAsync(bytes, cancellationToken);
        var text = System.Text.Encoding.Latin1.GetString(bytes, 0, read);
        var issues = new List<ValidationIssue>();
        if (read < 32768 || !text.Contains("CD001", StringComparison.Ordinal)) issues.Add(new("iso.signature", "ISO 9660 signature was not found in the primary volume descriptor."));
        var hasWim = text.Contains("install.wim", StringComparison.OrdinalIgnoreCase); var hasEsd = text.Contains("install.esd", StringComparison.OrdinalIgnoreCase);
        if (!hasWim && !hasEsd) issues.Add(new("iso.install-image", "install.wim/install.esd was not detected in the sampled ISO data; mount or extract media for authoritative inspection."));
        return new(full, new FileInfo(full).Length, hash, hasWim || hasEsd, hasWim ? "install.wim" : hasEsd ? "install.esd" : null, text.Contains("etfsboot.com", StringComparison.OrdinalIgnoreCase), text.Contains("efisys.bin", StringComparison.OrdinalIgnoreCase), "Unknown (requires DISM image metadata)", issues);
    }
}

public sealed class DryRunService
{
    public DryRunReport Plan(CustomizationProfile profile, string? sourceIso, string? outputIso)
    {
        var issues = ProfileValidator.Validate(profile).ToList();
        if (string.IsNullOrWhiteSpace(sourceIso) || !File.Exists(sourceIso)) issues.Add(new("source.missing", "Select an existing source ISO."));
        if (string.IsNullOrWhiteSpace(outputIso)) issues.Add(new("output.missing", "Choose a new output ISO path."));
        else if (!string.IsNullOrWhiteSpace(sourceIso) && Path.GetFullPath(sourceIso).Equals(Path.GetFullPath(outputIso), StringComparison.OrdinalIgnoreCase)) issues.Add(new("output.overwrite", "Output must not overwrite the source ISO."));
        var ops = new[] { new PlannedOperation("inspect", "Inspect source media and profile", "SAFE", false), new PlannedOperation("extract", "Extract ISO into an isolated workspace", "ADVANCED", true), new PlannedOperation("mount", "Mount selected Windows image (requires elevated DISM)", "ADVANCED", true), new PlannedOperation("customize", "Apply explicitly selected supported customizations", profile.RiskLevel, true), new PlannedOperation("rebuild", "Rebuild to a new ISO and calculate SHA-256", "ADVANCED", true) };
        return new(profile.Id, DateTimeOffset.UtcNow, ops, issues, issues.Count == 0);
    }
}

public sealed record ToolStatus(string Name, bool Available, string? Path, string Requirement);
public static class ToolDetector
{
    public static IReadOnlyList<ToolStatus> Detect()
    {
        var dism = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "dism.exe");
        var oscdimg = new[] { Environment.GetEnvironmentVariable("OSCDIMG"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Assessment and Deployment Kit", "Deployment Tools", "amd64", "Oscdimg", "oscdimg.exe") }.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x) && File.Exists(x));
        return [new("DISM", File.Exists(dism), File.Exists(dism) ? dism : null, "Windows servicing tool"), new("oscdimg", oscdimg is not null, oscdimg, "Windows ADK Deployment Tools (ISO creation)")];
    }
}
