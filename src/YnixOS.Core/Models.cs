namespace YnixOS.Core;

public enum RiskLevel { Safe, Advanced, Experimental }
public sealed record CustomizationProfile(string Id, string Name, int Version, string Description, string RiskLevel, string[] Applications, string[] Settings, string[] ProtectedComponents);
public sealed record ValidationIssue(string Code, string Message);
public sealed record ImageInfo(string Path, long SizeBytes, string Sha256, bool HasInstallImage, string? InstallImageName, bool HasBiosBoot, bool HasUefiBoot, string ArchitectureHint, IReadOnlyList<ValidationIssue> Issues);
public sealed record PlannedOperation(string Id, string Description, string Risk, bool Destructive);
public sealed record DryRunReport(string ProfileId, DateTimeOffset CreatedAt, IReadOnlyList<PlannedOperation> Operations, IReadOnlyList<ValidationIssue> Issues, bool CanProceed, IReadOnlyList<string> RequestedApplications, IReadOnlyList<string> RequestedSettings, IReadOnlyList<string> ProtectedComponents);

public static class ProfileValidator
{
    public static IReadOnlySet<string> SupportedSettingNames { get; } = new HashSet<string>(["Idioma", "Região", "Teclado", "FusoHorário", "NomeComputador", "Arquitetura"], StringComparer.OrdinalIgnoreCase);
    public static IReadOnlyList<string> RequiredProtectedComponents { get; } = ["Microsoft Defender", "Firewall do Windows", "Inicialização segura (Secure Boot)", "Windows Update", "Instalador do Windows", "Microsoft Store", "Componentes de rede", "Componentes de inicialização", "Drivers essenciais", "Pilha de manutenção do Windows", "Infraestrutura de atualização", "Interface do Windows", "Dependências de aplicativos modernos"];
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows Defender", "Microsoft Defender", "Windows Firewall", "Firewall do Windows", "Secure Boot", "Inicialização segura", "Inicialização segura (Secure Boot)",
        "Windows Update", "Windows Installer", "Instalador do Windows", "Microsoft Store",
        "Network Components", "Componentes de rede", "Boot Components", "Componentes de inicialização", "Essential Drivers", "Drivers essenciais",
        "Servicing Stack", "Pilha de manutenção do Windows", "Update Infrastructure", "Infraestrutura de atualização", "Windows Shell", "Interface do Windows",
        "Modern App Dependencies", "Dependências de aplicativos modernos"
    };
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
        if (p.Settings is not null)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var setting in p.Settings)
            {
                var separator = setting?.IndexOf('=') ?? -1;
                var name = separator > 0 ? setting![..separator].Trim() : string.Empty;
                var value = separator >= 0 && separator < setting!.Length - 1 ? setting[(separator + 1)..].Trim() : string.Empty;
                if (separator <= 0 || string.IsNullOrWhiteSpace(value)) { issues.Add(new("profile.setting-format", $"A configuração '{setting}' deve usar o formato Nome=Valor.")); continue; }
                if (!SupportedSettingNames.Contains(name)) { issues.Add(new("profile.setting-unsupported", $"A configuração '{name}' não pertence ao catálogo suportado.")); continue; }
                if (!seen.Add(name)) issues.Add(new("profile.setting-duplicate", $"A configuração '{name}' aparece mais de uma vez."));
            }
        }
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

