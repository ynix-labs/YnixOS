using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using YnixOS.Core;

namespace YnixOS.Engine;

public sealed record IsoBuildValidationResult(bool Valid, long SizeBytes, string Sha256, bool HasBiosBoot, bool HasUefiBoot, IReadOnlyList<string> Editions);
public sealed record IsoBuildResult(string OutputPath, long SizeBytes, string Sha256, bool HasBiosBoot, bool HasUefiBoot, IReadOnlyList<string> Editions);
public sealed record OscdimgRunResult(int ExitCode, string Output);

public interface IOscdimgRunner
{
    Task<OscdimgRunResult> RunAsync(string executable, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default);
}

public sealed class OscdimgRunner : IOscdimgRunner
{
    public async Task<OscdimgRunResult> RunAsync(string executable, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        using var process = new Process { StartInfo = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        foreach (var argument in arguments) process.StartInfo.ArgumentList.Add(argument);
        if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o oscdimg.");
        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(cancellationToken); }
        catch (OperationCanceledException) { try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } throw; }
        return new(process.ExitCode, (await output) + Environment.NewLine + (await error));
    }
}

public interface IFinalIsoInspector
{
    Task<IsoBuildValidationResult> ValidateAsync(string isoPath, CancellationToken cancellationToken = default);
}

public sealed class FinalIsoInspector : IFinalIsoInspector
{
    public async Task<IsoBuildValidationResult> ValidateAsync(string isoPath, CancellationToken cancellationToken = default)
    {
        var details = await new IsoInspectionService().InspectAsync(isoPath, cancellationToken: cancellationToken);
        var editions = details.Image.Editions.Select(x => x.Name).ToArray();
        var valid = details.SizeBytes > 0 && editions.Length > 0 && (details.HasBiosBoot || details.HasUefiBoot);
        return new(valid, details.SizeBytes, details.Sha256, details.HasBiosBoot, details.HasUefiBoot, editions);
    }
}

public sealed class IsoBuildService
{
    private readonly IOscdimgRunner _runner;
    private readonly IFinalIsoInspector _inspector;
    private readonly string? _oscdimgPath;
    private readonly string? _workspaceRoot;
    private readonly ILogger<IsoBuildService>? _logger;

    public IsoBuildService(IOscdimgRunner? runner = null, IFinalIsoInspector? inspector = null, string? oscdimgPath = null, string? workspaceRoot = null, ILogger<IsoBuildService>? logger = null)
    { _runner = runner ?? new OscdimgRunner(); _inspector = inspector ?? new FinalIsoInspector(); _oscdimgPath = oscdimgPath; _workspaceRoot = workspaceRoot; _logger = logger; }

    public async Task<IsoBuildResult> BuildAsync(string mediaRoot, string outputIso, CancellationToken cancellationToken = default)
    {
        _logger?.LogInformation("Iniciando geração de uma ISO em destino novo.");
        var media = Path.GetFullPath(mediaRoot);
        await IsoWorkspaceService.ValidateWorkspaceAsync(media, _workspaceRoot, cancellationToken);
        var destination = Path.GetFullPath(outputIso);
        if (!Path.GetExtension(destination).Equals(".iso", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("O destino da ISO deve usar a extensão .iso.", nameof(outputIso));
        if (File.Exists(destination) || Directory.Exists(destination)) throw new IOException("O destino já existe; escolha outro caminho para preservar qualquer arquivo anterior.");
        var parent = Path.GetDirectoryName(destination);
        if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent)) throw new DirectoryNotFoundException("A pasta de destino da ISO não existe.");
        ValidateWindowsMedia(media);

        var oscdimg = _oscdimgPath ?? ToolDetector.Detect().FirstOrDefault(t => t.Name == "oscdimg")?.Path;
        if (string.IsNullOrWhiteSpace(oscdimg) || !File.Exists(oscdimg)) { _logger?.LogWarning("A ferramenta oscdimg não está disponível."); throw new FileNotFoundException("A ferramenta oscdimg do Windows ADK não foi encontrada. Nenhuma ISO foi criada."); }
        var temporary = Path.Combine(parent, $".{Path.GetFileNameWithoutExtension(destination)}.{Guid.NewGuid():N}.temporaria.iso");
        var orderFile = Path.Combine(parent, $".{Path.GetFileNameWithoutExtension(destination)}.{Guid.NewGuid():N}.ordem.txt");
        try
        {
            await WriteBootOrderFileAsync(media, orderFile, cancellationToken);
            var arguments = CreateArguments(media, temporary, orderFile);
            var process = await _runner.RunAsync(oscdimg, arguments, cancellationToken);
            if (process.ExitCode != 0) throw new InvalidOperationException($"O oscdimg falhou (código {process.ExitCode}). {process.Output}");
            if (!File.Exists(temporary) || new FileInfo(temporary).Length == 0) throw new InvalidDataException("O oscdimg terminou sem gerar uma ISO não vazia.");

            var validation = await _inspector.ValidateAsync(temporary, cancellationToken);
            if (!validation.Valid || validation.Editions.Count == 0) throw new InvalidDataException("A ISO temporária não passou pela validação final de estrutura e edições.");
            var biosSource = FindBootFile(media, "boot\\etfsboot.com"); var efiSource = FindBootFile(media, "efi\\microsoft\\boot\\efisys.bin");
            if (biosSource is not null && !validation.HasBiosBoot || efiSource is not null && !validation.HasUefiBoot)
                throw new InvalidDataException("A ISO final não preservou os arquivos de inicialização BIOS/UEFI encontrados na origem.");
            File.Move(temporary, destination, false);
            _logger?.LogInformation("A ISO passou pela validação final e foi publicada no destino novo.");
            return new(destination, validation.SizeBytes, validation.Sha256, validation.HasBiosBoot, validation.HasUefiBoot, validation.Editions);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); if (File.Exists(orderFile)) File.Delete(orderFile); }
    }

    public static IReadOnlyList<string> CreateArguments(string mediaRoot, string outputIso, string? bootOrderFile = null)
    {
        var media = Path.GetFullPath(mediaRoot); var output = Path.GetFullPath(outputIso);
        var bios = FindBootFile(media, "boot\\etfsboot.com"); var efi = FindBootFile(media, "efi\\microsoft\\boot\\efisys.bin");
        if (bios is null && efi is null) throw new InvalidDataException("Não foram encontrados arquivos de inicialização BIOS nem UEFI.");
        var boot = bios is not null && efi is not null ? $"-bootdata:2#p0,e,b{bios}#pEF,e,b{efi}" : bios is not null ? $"-bootdata:1#p0,e,b{bios}" : $"-bootdata:1#pEF,e,b{efi}";
        var arguments = new List<string> { "-m", "-o", "-u2", "-udfver102", "-lYNIXOS", boot };
        if (!string.IsNullOrWhiteSpace(bootOrderFile)) arguments.Add("-yo" + Path.GetFullPath(bootOrderFile));
        arguments.Add(media); arguments.Add(output); return arguments;
    }

    private static async Task WriteBootOrderFileAsync(string mediaRoot, string orderFile, CancellationToken cancellationToken)
    {
        var candidates = new[]
        {
            "boot\\bcd", "boot\\boot.sdi", "boot\\bootfix.bin", "boot\\bootsect.exe", "boot\\etfsboot.com",
            "boot\\memtest.efi", "boot\\memtest.exe", "boot\\en-us\\bootsect.exe.mui", "efi\\boot\\bootx64.efi",
            "efi\\boot\\bootaa64.efi", "efi\\microsoft\\boot\\efisys.bin", "sources\\boot.wim",
            "x64\\boot\\bcd", "x64\\boot\\boot.sdi", "x64\\boot\\etfsboot.com", "x64\\efi\\microsoft\\boot\\efisys.bin", "x64\\sources\\boot.wim",
            "x86\\boot\\bcd", "x86\\boot\\boot.sdi", "x86\\boot\\etfsboot.com", "x86\\efi\\microsoft\\boot\\efisys.bin", "x86\\sources\\boot.wim",
            "arm64\\boot\\bcd", "arm64\\boot\\boot.sdi", "arm64\\boot\\etfsboot.com", "arm64\\efi\\microsoft\\boot\\efisys.bin", "arm64\\sources\\boot.wim"
        };
        var existing = candidates.Where(relative => File.Exists(Path.Combine(mediaRoot, relative))).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (existing.Length == 0) throw new InvalidDataException("Não foi possível preparar a ordem dos arquivos de inicialização.");
        await File.WriteAllTextAsync(orderFile, string.Join("\r\n", existing) + "\r\n", Encoding.ASCII, cancellationToken);
    }

    private static void ValidateWindowsMedia(string mediaRoot)
    {
        var install = new[] { "sources", "x64\\sources", "x86\\sources", "arm64\\sources" }.Any(folder =>
            File.Exists(Path.Combine(mediaRoot, folder, "install.wim")) || File.Exists(Path.Combine(mediaRoot, folder, "install.esd")));
        if (!install) throw new InvalidDataException("A mídia preparada não contém install.wim nem install.esd.");
        var setup = File.Exists(Path.Combine(mediaRoot, "setup.exe")) || new[] { "x64", "x86", "arm64" }.Any(arch => File.Exists(Path.Combine(mediaRoot, arch, "setup.exe")));
        if (!setup) throw new InvalidDataException("A mídia preparada não contém setup.exe.");
        if (FindBootFile(mediaRoot, "boot\\etfsboot.com") is null && FindBootFile(mediaRoot, "efi\\microsoft\\boot\\efisys.bin") is null)
            throw new InvalidDataException("A mídia preparada não contém arquivos de inicialização BIOS ou UEFI.");
    }

    private static string? FindBootFile(string mediaRoot, string relativePath)
    {
        var direct = Path.Combine(mediaRoot, relativePath);
        if (File.Exists(direct)) return direct;
        foreach (var arch in new[] { "x64", "x86", "arm64" })
        {
            var nested = Path.Combine(mediaRoot, arch, relativePath);
            if (File.Exists(nested)) return nested;
        }
        return null;
    }
}
