using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace YnixOS.Engine;

public sealed record DismCommandResult(int ExitCode, string Output);

public interface IDismCommandRunner
{
    Task<DismCommandResult> RunAsync(IReadOnlyList<string> arguments, IProgress<int>? progress = null, CancellationToken cancellationToken = default);
}

public sealed class DismCommandRunner : IDismCommandRunner
{
    private static readonly Regex Percent = new(@"(?<!\d)(\d{1,3})\.\d{1,2}%", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<DismCommandResult> RunAsync(IReadOnlyList<string> arguments, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "dism.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException("O DISM não foi encontrado.", executable);
        using var process = new Process { StartInfo = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        foreach (var argument in arguments) process.StartInfo.ArgumentList.Add(argument);
        if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o DISM.");

        // A solicitação de cancelamento não mata o DISM no meio de uma operação de servicing.
        // Isso evita deixar uma imagem em estado desconhecido; quem chama recebe progresso após a conclusão.
        var errorTask = process.StandardError.ReadToEndAsync();
        var lines = new List<string>();
        while (await process.StandardOutput.ReadLineAsync() is { } line)
        {
            lines.Add(line);
            var match = Percent.Match(line);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var value)) progress?.Report(Math.Clamp(value, 0, 100));
        }
        await process.WaitForExitAsync(CancellationToken.None);
        var error = await errorTask;
        if (!string.IsNullOrWhiteSpace(error)) lines.Add(error.Trim());
        return new(process.ExitCode, string.Join(Environment.NewLine, lines));
    }
}

public interface IAdministratorProbe { bool IsAdministrator(); }

public sealed class WindowsAdministratorProbe : IAdministratorProbe
{
    public bool IsAdministrator()
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}

public enum MountedImageState { Montada, Confirmada, Descartada }
public sealed record MountedImageManifest(int Version, string WorkingImagePath, string MountDirectory, string JobDirectory, int Index, DateTimeOffset MountedAtUtc, string State);

public sealed class ImageMountService
{
    private const long WorkingSpaceReserve = 2L * 1024 * 1024 * 1024;
    private const string ManifestName = ".ynixos-image-session.json";
    private readonly IDismCommandRunner _runner;
    private readonly IAdministratorProbe _administrator;
    private readonly IDismImageInspector _inspector;
    private readonly ILogger<ImageMountService>? _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ImageMountService(IDismCommandRunner? runner = null, IAdministratorProbe? administrator = null, IDismImageInspector? inspector = null, ILogger<ImageMountService>? logger = null)
    {
        _runner = runner ?? new DismCommandRunner();
        _administrator = administrator ?? new WindowsAdministratorProbe();
        _inspector = inspector ?? new DismImageInspector();
        _logger = logger;
    }

    public async Task<MountedImageSession> PrepareAndMountAsync(string sourceWim, int index, string workspaceRoot, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        _logger?.LogInformation("Preparando uma cópia WIM isolada para montar o índice {Index}.", index);
        if (!_administrator.IsAdministrator()) throw new UnauthorizedAccessException("A montagem e manutenção de imagens exigem uma sessão elevada como administrador.");
        if (index < 1) throw new ArgumentOutOfRangeException(nameof(index), "O índice da imagem deve ser maior que zero.");
        var source = Path.GetFullPath(sourceWim);
        if (!File.Exists(source)) throw new FileNotFoundException("O arquivo WIM não foi encontrado.", source);
        var sourceExtension = Path.GetExtension(source);
        if (!sourceExtension.Equals(".wim", StringComparison.OrdinalIgnoreCase) && !sourceExtension.Equals(".esd", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Somente imagens WIM ou ESD podem ser preparadas para manutenção.");

        var root = Path.GetFullPath(workspaceRoot);
        EnsureWorkspaceIsSeparateFromRemovableSource(source, root, new DriveInfo(Path.GetPathRoot(source)!).DriveType);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException("A pasta de trabalho deve existir antes de preparar a imagem.");
        var jobRoot = Path.Combine(root, "YnixOS-" + Guid.NewGuid().ToString("N"));
        var workingWim = Path.Combine(jobRoot, "install.wim");
        var mountDirectory = Path.Combine(jobRoot, "montagem");
        Directory.CreateDirectory(jobRoot);
        try
        {
            var info = await _inspector.InspectAsync(source, cancellationToken: cancellationToken);
            var selected = info.Editions.SingleOrDefault(x => x.Index == index);
            if (selected is null) throw new ArgumentOutOfRangeException(nameof(index), $"O índice {index} não existe na imagem WIM.");
            var drive = new DriveInfo(Path.GetPathRoot(jobRoot)!);
            var required = checked(new FileInfo(source).Length + (selected.SizeBytes ?? 0) + WorkingSpaceReserve);
            if (drive.AvailableFreeSpace < required) throw new IOException($"Espaço insuficiente na unidade de trabalho. Necessário estimado: {required:N0} bytes; disponível: {drive.AvailableFreeSpace:N0} bytes.");

            var workingIndex = index;
            if (sourceExtension.Equals(".esd", StringComparison.OrdinalIgnoreCase))
            {
                var export = await _runner.RunAsync(["/Export-Image", $"/SourceImageFile:{source}", $"/SourceIndex:{index}", $"/DestinationImageFile:{workingWim}", "/Compress:max", "/CheckIntegrity"], progress, cancellationToken);
                if (export.ExitCode != 0) throw new InvalidOperationException($"O DISM não conseguiu exportar o índice ESD para um WIM de trabalho (código {export.ExitCode}). {export.Output}");
                workingIndex = 1;
            }
            else await CopyImageAsync(source, workingWim, cancellationToken);
            Directory.CreateDirectory(mountDirectory);
            if (Directory.EnumerateFileSystemEntries(mountDirectory).Any()) throw new IOException("A pasta de montagem não está vazia.");
            var result = await _runner.RunAsync(["/Mount-Image", $"/ImageFile:{workingWim}", $"/Index:{workingIndex}", $"/MountDir:{mountDirectory}", "/CheckIntegrity"], progress, cancellationToken);
            if (result.ExitCode != 0) throw new InvalidOperationException($"O DISM não conseguiu montar a cópia de trabalho (código {result.ExitCode}). {result.Output}");
            var session = new MountedImageSession(this, workingWim, mountDirectory, jobRoot, workingIndex);
            await WriteManifestAsync(session, MountedImageState.Montada, cancellationToken);
            _logger?.LogInformation("A imagem de trabalho foi montada com manifesto de recuperação.");
            return session;
        }
        catch
        {
            // A pasta permanece se o DISM chegou a iniciar: não removemos estado de servicing incerto.
            if (!Directory.Exists(mountDirectory) && Directory.Exists(jobRoot)) Directory.Delete(jobRoot, true);
            throw;
        }
    }

    public async Task<MountedImageSession> RecoverAsync(string jobDirectory, CancellationToken cancellationToken = default)
    {
        if (!_administrator.IsAdministrator()) throw new UnauthorizedAccessException("A recuperação de uma montagem exige uma sessão elevada como administrador.");
        var jobRoot = Path.GetFullPath(jobDirectory);
        var manifestPath = Path.Combine(jobRoot, ManifestName);
        if (!Directory.Exists(jobRoot) || !File.Exists(manifestPath)) throw new InvalidDataException("A pasta não contém um manifesto de sessão de imagem recuperável.");
        var attributes = File.GetAttributes(manifestPath);
        if ((attributes & FileAttributes.ReparsePoint) != 0) throw new UnauthorizedAccessException("O manifesto da sessão não pode ser um link simbólico.");
        await using var stream = File.OpenRead(manifestPath);
        var manifest = await JsonSerializer.DeserializeAsync<MountedImageManifest>(stream, cancellationToken: cancellationToken);
        if (manifest is null || manifest.Version != 1 || manifest.State != "Montada" || manifest.Index < 1) throw new InvalidDataException("O manifesto não descreve uma sessão montada válida.");
        var expectedImage = Path.Combine(jobRoot, "install.wim");
        var expectedMount = Path.Combine(jobRoot, "montagem");
        if (!Path.GetFullPath(manifest.JobDirectory).Equals(jobRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFullPath(manifest.WorkingImagePath).Equals(expectedImage, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFullPath(manifest.MountDirectory).Equals(expectedMount, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Os caminhos da sessão não correspondem à sua pasta isolada.");
        var inventory = await _runner.RunAsync(["/Get-MountedImageInfo", "/English"], cancellationToken: cancellationToken);
        if (inventory.ExitCode != 0) throw new InvalidOperationException($"O DISM não conseguiu consultar as montagens existentes (código {inventory.ExitCode}). {inventory.Output}");
        if (!ContainsMatchingMount(inventory.Output, expectedMount, expectedImage))
            throw new InvalidDataException("O DISM não confirmou que esta imagem e esta pasta estão montadas; a sessão não será alterada.");
        return new MountedImageSession(this, expectedImage, expectedMount, jobRoot, manifest.Index);
    }

    internal async Task FinishAsync(MountedImageSession session, bool commit, IProgress<int>? progress, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (session.State != MountedImageState.Montada) throw new InvalidOperationException("A sessão já foi finalizada.");
            if (!Directory.Exists(session.MountDirectory) || !Directory.Exists(session.JobDirectory)) throw new DirectoryNotFoundException("A pasta de montagem não existe; a sessão foi preservada para recuperação manual com DISM.");
            if (!_administrator.IsAdministrator()) throw new UnauthorizedAccessException("A desmontagem exige uma sessão elevada como administrador.");
            var args = new List<string> { "/Unmount-Image", $"/MountDir:{session.MountDirectory}", commit ? "/Commit" : "/Discard" };
            if (commit) args.Add("/CheckIntegrity");
            var result = await _runner.RunAsync(args, progress, cancellationToken);
            if (result.ExitCode != 0) throw new InvalidOperationException($"O DISM não conseguiu {(commit ? "confirmar" : "descartar")} a imagem (código {result.ExitCode}). A montagem foi mantida para recuperação. {result.Output}");
            session.SetState(commit ? MountedImageState.Confirmada : MountedImageState.Descartada);
            try { await WriteManifestAsync(session, session.State, cancellationToken); }
            catch (Exception ex) { throw new IOException("O DISM finalizou a imagem, mas não foi possível atualizar o manifesto de recuperação.", ex); }
            if (Directory.Exists(session.MountDirectory)) Directory.Delete(session.MountDirectory, false);
            if (!commit && Directory.Exists(session.JobDirectory)) Directory.Delete(session.JobDirectory, true);
            _logger?.LogInformation("A imagem de trabalho foi {State}.", commit ? "confirmada" : "descartada");
        }
        finally { _gate.Release(); }
    }

    private static async Task WriteManifestAsync(MountedImageSession session, MountedImageState state, CancellationToken cancellationToken)
    {
        var path = Path.Combine(session.JobDirectory, ManifestName);
        var temporary = path + ".tmp";
        await using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(stream, new MountedImageManifest(1, session.WorkingImagePath, session.MountDirectory, session.JobDirectory, session.Index, DateTimeOffset.UtcNow, state.ToString()), cancellationToken: cancellationToken);
            await stream.FlushAsync(cancellationToken); stream.Flush(true);
        }
        File.Move(temporary, path, true);
    }

    private static bool ContainsMatchingMount(string output, string mountPath, string imagePath)
    {
        string? currentMount = null; string? currentImage = null;
        foreach (var raw in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim(); var colon = line.IndexOf(':');
            if (colon < 0) continue;
            var key = line[..colon].Trim(); var value = line[(colon + 1)..].Trim().Trim('"');
            if (key.Equals("Index", StringComparison.OrdinalIgnoreCase)) { currentMount = null; currentImage = null; }
            else if (key.Equals("Mount Dir", StringComparison.OrdinalIgnoreCase)) currentMount = value;
            else if (key.Equals("Image File", StringComparison.OrdinalIgnoreCase)) currentImage = value;
            if (currentMount?.Equals(mountPath, StringComparison.OrdinalIgnoreCase) == true && currentImage?.Equals(imagePath, StringComparison.OrdinalIgnoreCase) == true) return true;
        }
        return false;
    }

    private static async Task CopyImageAsync(string source, string destination, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 4 * 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4 * 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await input.CopyToAsync(output, 4 * 1024 * 1024, cancellationToken);
        await output.FlushAsync(cancellationToken);
    }

    public static void EnsureWorkspaceIsSeparateFromRemovableSource(string sourcePath, string workspacePath, DriveType sourceDriveType)
    {
        if (sourceDriveType != DriveType.Removable) return;
        var sourceRoot = Path.GetPathRoot(Path.GetFullPath(sourcePath));
        var workspaceRoot = Path.GetPathRoot(Path.GetFullPath(workspacePath));
        if (sourceRoot is not null && workspaceRoot is not null && sourceRoot.Equals(workspaceRoot, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("A pasta de trabalho não pode ficar na mesma unidade removível da imagem de origem. Escolha uma unidade local para preservar o pendrive.");
    }
}

public sealed class MountedImageSession
{
    private readonly ImageMountService _owner;
    public string WorkingImagePath { get; }
    public string MountDirectory { get; }
    public string JobDirectory { get; }
    public int Index { get; }
    public MountedImageState State { get; private set; } = MountedImageState.Montada;

    internal MountedImageSession(ImageMountService owner, string workingImagePath, string mountDirectory, string jobDirectory, int index)
    {
        _owner = owner; WorkingImagePath = workingImagePath; MountDirectory = mountDirectory; JobDirectory = jobDirectory; Index = index;
    }

    public Task ConfirmarAsync(IProgress<int>? progress = null, CancellationToken cancellationToken = default) => _owner.FinishAsync(this, true, progress, cancellationToken);
    public Task DescartarAsync(IProgress<int>? progress = null, CancellationToken cancellationToken = default) => _owner.FinishAsync(this, false, progress, cancellationToken);
    internal void SetState(MountedImageState state) => State = state;
}
