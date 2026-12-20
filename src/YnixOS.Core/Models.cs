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
        if (p is null) return [new("profile.null", "O perfil está vazio.")];
        if (string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 80 || p.Id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))) issues.Add(new("profile.id", "O identificador deve usar letras, números, ponto, sublinhado ou hífen (máximo de 80 caracteres)."));
        if (string.IsNullOrWhiteSpace(p.Name)) issues.Add(new("profile.name", "O nome do perfil é obrigatório."));
        if (p.Version < 1) issues.Add(new("profile.version", "A versão do perfil deve ser maior que zero."));
        if (!TryParseRisk(p.RiskLevel, out _)) issues.Add(new("profile.risk", "O nível de risco deve ser SEGURO, AVANÇADO ou EXPERIMENTAL."));
        if (p.Applications is null || p.Settings is null || p.ProtectedComponents is null) issues.Add(new("profile.collections", "As listas do perfil precisam estar presentes."));
        if (p.Applications?.Any(x => Protected.Contains(x)) == true) issues.Add(new("profile.protected", "O perfil solicita remover um componente protegido."));
        if (p.Applications is { Length: > 0 } && !issues.Any(x => x.Code == "profile.protected")) issues.Add(new("profile.catalog-unavailable", "As alterações de aplicativos não podem ser executadas: o catálogo de componentes revisado ainda não foi implementado."));
        if (p.Settings is { Length: > 0 }) issues.Add(new("profile.settings-unavailable", "As alterações de registro e configurações ainda não podem ser executadas."));
        return issues;
    }

    private static bool TryParseRisk(string? value, out RiskLevel risk)
    {
        risk = value?.Trim().ToUpperInvariant() switch
        {
            "SEGURO" or "SAFE" => RiskLevel.Safe,
            "AVANÇADO" or "ADVANCED" => RiskLevel.Advanced,
            "EXPERIMENTAL" => RiskLevel.Experimental,
            _ => (RiskLevel)(-1)
        };
        return Enum.IsDefined(risk);
    }
}

