using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using YnixOS.Core;

namespace YnixOS.Engine;

public sealed class ProfileService
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };
    public async Task<(CustomizationProfile? Profile, IReadOnlyList<ValidationIssue> Issues)> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        string full;
        try { full = Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return (null, [new("profile.path", "O caminho do perfil é inválido: " + ex.Message)]); }
        if (!File.Exists(full)) return (null, [new("profile.missing", "O arquivo do perfil não foi encontrado.")]);
        try { await using var file = File.OpenRead(full); var p = await JsonSerializer.DeserializeAsync<CustomizationProfile>(file, Options, cancellationToken); return (p, ProfileCustomizationService.ValidateProfile(p)); }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return (null, [new("profile.read", ex.Message)]); }
    }

    public async Task<string> ImportAsync(string sourcePath, string destinationDirectory, CancellationToken cancellationToken = default)
    {
        var (profile, issues) = await LoadAsync(sourcePath, cancellationToken);
        if (profile is null || issues.Count > 0) throw new InvalidDataException("O perfil de origem não passou na validação: " + string.Join("; ", issues.Select(x => x.Message)));
        var directory = Path.GetFullPath(destinationDirectory);
        Directory.CreateDirectory(directory);
        return await WriteNewAsync(profile, Path.Combine(directory, profile.Id + ".json"), cancellationToken);
    }

    public async Task<string> ExportAsync(string sourcePath, string destinationPath, CancellationToken cancellationToken = default)
    {
        var (profile, issues) = await LoadAsync(sourcePath, cancellationToken);
        if (profile is null || issues.Count > 0) throw new InvalidDataException("O perfil de origem não passou na validação: " + string.Join("; ", issues.Select(x => x.Message)));
        var destination = Path.GetFullPath(destinationPath);
        if (!Path.GetExtension(destination).Equals(".json", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("O destino da exportação deve usar a extensão .json.", nameof(destinationPath));
        var parent = Path.GetDirectoryName(destination)!;
        if (!Directory.Exists(parent)) throw new DirectoryNotFoundException("A pasta de destino da exportação não existe.");
        return await WriteNewAsync(profile, destination, cancellationToken);
    }

    public async Task<string> DuplicateAsync(string sourcePath, string newId, string newName, string destinationDirectory, CancellationToken cancellationToken = default)
    {
        var (profile, issues) = await LoadAsync(sourcePath, cancellationToken);
        if (profile is null || issues.Count > 0) throw new InvalidDataException("O perfil de origem não passou na validação: " + string.Join("; ", issues.Select(x => x.Message)));
        var duplicate = profile with { Id = newId, Name = newName };
        issues = ProfileCustomizationService.ValidateProfile(duplicate);
        if (issues.Count > 0) throw new InvalidDataException("A cópia do perfil não passou na validação: " + string.Join("; ", issues.Select(x => x.Message)));
        var directory = Path.GetFullPath(destinationDirectory);
        Directory.CreateDirectory(directory);
        return await WriteNewAsync(duplicate, Path.Combine(directory, duplicate.Id + ".json"), cancellationToken);
    }

    public async Task<IReadOnlyList<string>> CompareAsync(string firstPath, string secondPath, CancellationToken cancellationToken = default)
    {
        var firstResult = await LoadAsync(firstPath, cancellationToken);
        var secondResult = await LoadAsync(secondPath, cancellationToken);
        if (firstResult.Profile is null || firstResult.Issues.Count > 0 || secondResult.Profile is null || secondResult.Issues.Count > 0)
            throw new InvalidDataException("Os dois perfis precisam ser válidos para comparação.");
        var first = firstResult.Profile; var second = secondResult.Profile;
        var changes = new List<string>();
        if (first.Name != second.Name) changes.Add($"Nome: {first.Name} → {second.Name}");
        if (first.Description != second.Description) changes.Add("A descrição é diferente.");
        if (first.RiskLevel != second.RiskLevel) changes.Add($"Risco: {first.RiskLevel} → {second.RiskLevel}");
        AddSetDifference("Aplicativos apenas no primeiro", first.Applications, second.Applications);
        AddSetDifference("Aplicativos apenas no segundo", second.Applications, first.Applications);
        AddSetDifference("Configurações apenas no primeiro", first.Settings, second.Settings);
        AddSetDifference("Configurações apenas no segundo", second.Settings, first.Settings);
        AddSetDifference("Proteções apenas no primeiro", first.ProtectedComponents, second.ProtectedComponents);
        AddSetDifference("Proteções apenas no segundo", second.ProtectedComponents, first.ProtectedComponents);
        return changes;

        void AddSetDifference(string label, string[] values, string[] other)
        {
            var difference = values.Except(other, StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            if (difference.Length > 0) changes.Add($"{label}: {string.Join(", ", difference)}");
        }
    }

    private static async Task<string> WriteNewAsync(CustomizationProfile profile, string destination, CancellationToken cancellationToken)
    {
        var parent = Path.GetDirectoryName(destination) ?? throw new ArgumentException("O destino não possui uma pasta válida.", nameof(destination));
        if (!Directory.Exists(parent)) throw new DirectoryNotFoundException("A pasta de destino não existe.");
        if (File.Exists(destination) || Directory.Exists(destination)) throw new IOException("O arquivo de destino já existe; nenhum perfil foi sobrescrito.");
        var temporary = Path.Combine(parent, "." + Path.GetFileName(destination) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 16 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, profile, new JsonSerializerOptions(Options) { WriteIndented = true }, cancellationToken);
                await stream.FlushAsync(cancellationToken); stream.Flush(true);
            }
            File.Move(temporary, destination, false);
            return destination;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
public sealed class ImageInspector
{
    public Task<ImageInfo> InspectAsync(string path, CancellationToken cancellationToken = default) => InspectCoreAsync(path, calculateHash: true, cancellationToken);

    /// <summary>Validates image descriptors without hashing the full file or mounting it.</summary>
    public Task<ImageInfo> InspectStructureAsync(string path, CancellationToken cancellationToken = default) => InspectCoreAsync(path, calculateHash: false, cancellationToken);

    private static async Task<ImageInfo> InspectCoreAsync(string path, bool calculateHash, CancellationToken cancellationToken)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full)) throw new FileNotFoundException("A ISO de origem não foi encontrada.", full);
        await using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true);
        var length = stream.Length; var hash = calculateHash ? Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)) : string.Empty;
        var pvd = new byte[7]; if (length >= 32775) { stream.Position = 32768; await stream.ReadExactlyAsync(pvd, cancellationToken); }
        var pvdValid = pvd[0] == 1 && Encoding.ASCII.GetString(pvd, 1, 5) == "CD001" && pvd[6] == 1;
        var udfValid = false;
        if (length >= 19L * 2048)
        {
            var recognition = new byte[3 * 2048]; stream.Position = 16L * 2048; await stream.ReadExactlyAsync(recognition, cancellationToken);
            var first = Encoding.ASCII.GetString(recognition, 1, 5);
            var second = Encoding.ASCII.GetString(recognition, 2049, 5);
            var third = Encoding.ASCII.GetString(recognition, 4097, 5);
            udfValid = recognition[0] == 0 && first == "BEA01" && recognition[2048] == 0 && (second is "NSR02" or "NSR03") && recognition[4096] == 0 && third == "TEA01";
        }
        var issues = new List<ValidationIssue>(); if (!pvdValid && !udfValid) issues.Add(new("iso.signature", "Não foi encontrada uma sequência reconhecida ISO 9660 ou UDF nos descritores da imagem."));
        return new(full, length, hash, false, null, false, false, "Desconhecida (consulte a imagem de instalação com o DISM)", issues);
    }
}

public sealed class DryRunService
{
    public async Task<DryRunReport> PlanAsync(CustomizationProfile profile, string? sourceIso, string? outputIso, CancellationToken cancellationToken = default)
    {
        var issues = ProfileValidator.Validate(profile).ToList();
        ImageInfo? sourceInfo = null;
        if (string.IsNullOrWhiteSpace(sourceIso) || !File.Exists(sourceIso)) issues.Add(new("source.missing", "Selecione uma ISO de origem existente."));
        else
        {
            try { sourceInfo = await new ImageInspector().InspectStructureAsync(sourceIso, cancellationToken); issues.AddRange(sourceInfo.Issues); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { issues.Add(new("source.read", ex.Message)); }
        }
        if (string.IsNullOrWhiteSpace(outputIso)) issues.Add(new("output.missing", "Escolha um novo caminho para a ISO de saída."));
        else
        {
            var outputFull = Path.GetFullPath(outputIso);
            if (!string.IsNullOrWhiteSpace(sourceIso) && Path.GetFullPath(sourceIso).Equals(outputFull, StringComparison.OrdinalIgnoreCase)) issues.Add(new("output.overwrite", "A saída não pode sobrescrever a ISO de origem."));
            if (File.Exists(outputFull)) issues.Add(new("output.exists", "O arquivo de saída já existe; escolha outro destino."));
            var parent = Path.GetDirectoryName(outputFull);
            if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent)) issues.Add(new("output.directory", "A pasta de saída não existe."));
        }
        foreach (var tool in ToolDetector.Detect().Where(t => !t.Available)) issues.Add(new($"tool.missing.{tool.Name.ToLowerInvariant()}", $"A ferramenta obrigatória {tool.Name} não está disponível: {tool.Requirement}."));
        var hasProfileChanges = profile.Applications is { Length: > 0 } || profile.Settings is { Length: > 0 };
        var customizationDescription = hasProfileChanges
            ? "Aplicar somente as personalizações solicitadas que passarem pelo catálogo e pelas regras de compatibilidade."
            : "Nenhuma alteração de componente ou configuração foi selecionada neste perfil.";
        var ops = new[] { new PlannedOperation("inspect", "Analisar a ISO de origem e o perfil", "SAFE", false), new PlannedOperation("extract", "Extrair a ISO para uma área de trabalho isolada", "ADVANCED", true), new PlannedOperation("mount", "Montar a imagem do Windows selecionada (o DISM elevado é necessário)", "ADVANCED", true), new PlannedOperation("customize", customizationDescription, profile.RiskLevel, hasProfileChanges), new PlannedOperation("rebuild", "Gerar uma nova ISO e calcular o SHA-256", "ADVANCED", true) };
        var protectedComponents = ProfileValidator.RequiredProtectedComponents
            .Concat(profile.ProtectedComponents ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new(profile.Id, DateTimeOffset.UtcNow, ops, issues, issues.Count == 0 && sourceInfo is not null,
            profile.Applications ?? [], profile.Settings ?? [], protectedComponents);
    }
}

public sealed record ToolStatus(string Name, bool Available, string? Path, string Requirement);
public static class ToolDetector
{
    public static IReadOnlyList<ToolStatus> Detect()
    {
        var dism = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "dism.exe");
        var oscdimg = new[] { Environment.GetEnvironmentVariable("OSCDIMG"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Assessment and Deployment Kit", "Deployment Tools", "amd64", "Oscdimg", "oscdimg.exe"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Assessment and Deployment Kit", "Deployment Tools", "arm64", "Oscdimg", "oscdimg.exe") }.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x) && File.Exists(x));
        return [new("DISM", File.Exists(dism), File.Exists(dism) ? dism : null, "Ferramenta de manutenção do Windows"), new("oscdimg", oscdimg is not null, oscdimg, "Ferramentas de Implantação do Windows ADK (criação de ISO)")];
    }
}



