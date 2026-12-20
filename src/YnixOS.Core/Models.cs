namespace YnixOS.Core;

public enum RiskLevel { Safe, Advanced, Experimental }
public sealed record CustomizationProfile(string Id, string Name, int Version, string Description, string RiskLevel, string[] Applications, string[] Settings, string[] ProtectedComponents);
public sealed record ValidationIssue(string Code, string Message);
public sealed record ImageInfo(string Path, long SizeBytes, string Sha256, bool HasInstallImage, string? InstallImageName, bool HasBiosBoot, bool HasUefiBoot, string ArchitectureHint, IReadOnlyList<ValidationIssue> Issues);
public sealed record PlannedOperation(string Id, string Description, string Risk, bool Destructive);
public sealed record DryRunReport(string ProfileId, DateTimeOffset CreatedAt, IReadOnlyList<PlannedOperation> Operations, IReadOnlyList<ValidationIssue> Issues, bool CanProceed);

public static class ProfileValidator
{
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase) { "Windows Defender", "Windows Update", "Windows Installer", "Microsoft Store", "Network Components", "Boot Components", "Servicing Stack", "Windows Shell" };
    public static IReadOnlyList<ValidationIssue> Validate(CustomizationProfile? p)
    {
        var issues = new List<ValidationIssue>();
        if (p is null) return [new("profile.null", "Profile is empty.")];
        if (string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 80 || p.Id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))) issues.Add(new("profile.id", "Profile ID must use letters, numbers, dot, underscore or hyphen (max 80 chars)."));
        if (string.IsNullOrWhiteSpace(p.Name)) issues.Add(new("profile.name", "Profile name is required."));
        if (p.Version < 1) issues.Add(new("profile.version", "Profile version must be positive."));
        if (!Enum.TryParse<RiskLevel>(p.RiskLevel, true, out _)) issues.Add(new("profile.risk", "Risk level must be SAFE, ADVANCED or EXPERIMENTAL."));
        if (p.Applications is null || p.Settings is null || p.ProtectedComponents is null) issues.Add(new("profile.collections", "Profile collections must be present."));
        if (p.Applications?.Any(x => Protected.Contains(x)) == true) issues.Add(new("profile.protected", "Profile requests removal of a protected component."));
        return issues;
    }
}
