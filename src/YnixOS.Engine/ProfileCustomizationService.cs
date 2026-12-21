using YnixOS.Core;

namespace YnixOS.Engine;

/// <summary>Applies catalogued locale and setup settings through a validated unattended file on managed media.</summary>
public sealed class ProfileCustomizationService(UnattendService? unattend = null, UnattendMediaService? media = null)
{
    private readonly UnattendService _unattend = unattend ?? new();
    private readonly UnattendMediaService _media = media ?? new();

    public static IReadOnlyList<string> GetEffectiveSettings(CustomizationProfile profile)
    {
        var values = ReadSettings(profile);
        var effective = new List<string>
        {
            $"Idioma={Get("Idioma", "pt-BR")}",
            $"Região={Get("Região", "pt-BR")}",
            $"Teclado={Get("Teclado", "0416:00000416")}",
            $"FusoHorário={Get("FusoHorário", "E. South America Standard Time")}",
            $"Arquitetura={Get("Arquitetura", "x64")}"
        };
        if (values.TryGetValue("NomeComputador", out var computerName) && !string.IsNullOrWhiteSpace(computerName))
            effective.Insert(4, $"NomeComputador={computerName}");
        return effective;

        string Get(string key, string fallback) => values.TryGetValue(key, out var value) ? value : fallback;
    }

    public static IReadOnlyList<ValidationIssue> ValidateProfile(CustomizationProfile? profile)
    {
        var issues = ProfileValidator.Validate(profile).ToList();
        if (profile is null || profile.Settings is null || profile.Applications is null || issues.Any(x => x.Code.StartsWith("profile.setting-", StringComparison.Ordinal))) return issues;
        try { _ = new UnattendService().Generate(CreateOptions(profile)); }
        catch (ArgumentException ex) { issues.Add(new("profile.setting-value", "Valor de configuração inválido: " + ex.Message)); }
        return issues;
    }

    public async Task<UnattendMediaResult> ApplyAsync(CustomizationProfile profile, string mediaRoot, CancellationToken cancellationToken = default)
    {
        var issues = ValidateProfile(profile);
        if (issues.Count > 0) throw new InvalidDataException("O perfil não pode ser aplicado: " + string.Join("; ", issues.Select(x => x.Message)));
        if (profile.Applications.Length > 0) throw new InvalidDataException("O catálogo de remoção de aplicativos ainda não está disponível; nenhum aplicativo foi alterado.");
        var xml = _unattend.Generate(CreateOptions(profile));
        var temporary = Path.Combine(Path.GetTempPath(), "ynix-perfil-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            await File.WriteAllTextAsync(temporary, xml, new System.Text.UTF8Encoding(false), cancellationToken);
            return await _media.ApplyAsync(mediaRoot, temporary, cancellationToken);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }

    }

    private static UnattendOptions CreateOptions(CustomizationProfile profile)
    {
        var values = ReadSettings(profile);
        string Get(string key, string fallback) => values.TryGetValue(key, out var value) ? value : fallback;
        return new(Get("Idioma", "pt-BR"), Get("Região", "pt-BR"), Get("Teclado", "0416:00000416"), Get("FusoHorário", "E. South America Standard Time"), string.IsNullOrWhiteSpace(Get("NomeComputador", "")) ? null : Get("NomeComputador", ""), Get("Arquitetura", "x64"));
    }

    private static Dictionary<string, string> ReadSettings(CustomizationProfile profile)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in profile.Settings) { var split = item.IndexOf('='); values.Add(item[..split].Trim(), item[(split + 1)..].Trim()); }
        return values;
    }
}
