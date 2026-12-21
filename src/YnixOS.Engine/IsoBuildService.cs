using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Extensions.Logging;
using YnixOS.Core;

namespace YnixOS.Engine;

public sealed record IsoBuildValidationResult(bool Valid, long SizeBytes, string Sha256, bool HasBiosBoot, bool HasUefiBoot, IReadOnlyList<string> Editions);
public sealed record IsoBuildResult(string OutputPath, long SizeBytes, string Sha256, bool HasBiosBoot, bool HasUefiBoot, IReadOnlyList<string> Editions);

public interface IIsoImageWriter
{
    Task CreateAsync(string mediaRoot, string destination, CancellationToken cancellationToken = default);
}

/// <summary>Creates UDF 1.02 bootable images with the IMAPI2FS component built into Windows.</summary>
public sealed class WindowsIsoImageWriter : IIsoImageWriter
{
    private const int UdfFileSystem = 4;
    private const int NoEmulation = 0;

    public Task CreateAsync(string mediaRoot, string destination, CancellationToken cancellationToken = default) => Task.Run(() =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("A geração de ISO usa o componente de imagem incluído no Windows.");
#pragma warning disable CA1416
        var image = Activator.CreateInstance(Type.GetTypeFromProgID("IMAPI2FS.MsftFileSystemImage")!) ?? throw new InvalidOperationException("O componente de imagem do Windows não iniciou.");
#pragma warning restore CA1416
        try
        {
            dynamic fsi = image;
            fsi.FileSystemsToCreate = UdfFileSystem;
            fsi.UDFRevision = 0x102;
            fsi.VolumeName = "YNIXOS";
            fsi.Root.AddTree(Path.GetFullPath(mediaRoot), false);
            var options = new List<object>();
            var bios = FindBootFile(mediaRoot, "boot\\etfsboot.com");
            var efi = FindBootFile(mediaRoot, "efi\\microsoft\\boot\\efisys.bin");
            if (bios is not null) options.Add(CreateBootOptions(bios, 0));
            if (efi is not null) options.Add(CreateBootOptions(efi, 0xEF));
            if (options.Count == 0) throw new InvalidDataException("A mídia não contém um arquivo de inicialização BIOS nem UEFI.");
            fsi.BootImageOptionsArray = options.ToArray();
            dynamic result = fsi.CreateResultImage();
            IStream stream = (IStream)result.ImageStream;
            using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, FileOptions.SequentialScan);
            var buffer = new byte[1024 * 1024];
            var readCount = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    stream.Read(buffer, buffer.Length, readCount);
                    var count = Marshal.ReadInt32(readCount);
                    if (count <= 0) break;
                    output.Write(buffer, 0, count);
                }
            }
            finally { Marshal.FreeHGlobal(readCount); if (Marshal.IsComObject(stream)) Marshal.ReleaseComObject(stream); }
            output.Flush(true);
        }
        finally { if (Marshal.IsComObject(image)) Marshal.ReleaseComObject(image); }
    }, cancellationToken);

    private static object CreateBootOptions(string path, int platform)
    {
#pragma warning disable CA1416
        dynamic boot = Activator.CreateInstance(Type.GetTypeFromProgID("IMAPI2FS.BootOptions")!)!;
#pragma warning restore CA1416
        boot.PlatformId = platform;
        boot.Emulation = NoEmulation;
        boot.AssignBootImage(CreateMemoryStream(File.ReadAllBytes(path)));
        return boot;
    }

    private static IStream CreateMemoryStream(byte[] bytes)
    {
        Marshal.ThrowExceptionForHR(CreateStreamOnHGlobal(IntPtr.Zero, true, out var stream));
        stream.Write(bytes, bytes.Length, IntPtr.Zero);
        stream.Seek(0, 0, IntPtr.Zero);
        return stream;
    }

    private static string? FindBootFile(string root, string relative)
    {
        var direct = Path.Combine(root, relative);
        if (File.Exists(direct)) return direct;
        foreach (var arch in new[] { "x64", "x86", "arm64" })
        {
            var nested = Path.Combine(root, arch, relative);
            if (File.Exists(nested)) return nested;
        }
        return null;
    }

    [DllImport("ole32.dll", PreserveSig = true)]
    private static extern int CreateStreamOnHGlobal(IntPtr hGlobal, [MarshalAs(UnmanagedType.Bool)] bool deleteOnRelease, out IStream stream);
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
        return new(details.SizeBytes > 0 && editions.Length > 0 && (details.HasBiosBoot || details.HasUefiBoot), details.SizeBytes, details.Sha256, details.HasBiosBoot, details.HasUefiBoot, editions);
    }
}

public sealed class IsoBuildService
{
    private readonly IIsoImageWriter _writer;
    private readonly IFinalIsoInspector _inspector;
    private readonly string? _workspaceRoot;
    private readonly ILogger<IsoBuildService>? _logger;

    public IsoBuildService(IIsoImageWriter? writer = null, IFinalIsoInspector? inspector = null, string? workspaceRoot = null, ILogger<IsoBuildService>? logger = null)
    { _writer = writer ?? new WindowsIsoImageWriter(); _inspector = inspector ?? new FinalIsoInspector(); _workspaceRoot = workspaceRoot; _logger = logger; }

    public async Task<IsoBuildResult> BuildAsync(string mediaRoot, string outputIso, CancellationToken cancellationToken = default)
    {
        _logger?.LogInformation("Iniciando geração de ISO com recursos do Windows.");
        var media = Path.GetFullPath(mediaRoot);
        await IsoWorkspaceService.ValidateWorkspaceAsync(media, _workspaceRoot, cancellationToken);
        var destination = Path.GetFullPath(outputIso);
        if (!Path.GetExtension(destination).Equals(".iso", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("O destino da ISO deve usar a extensão .iso.", nameof(outputIso));
        if (File.Exists(destination) || Directory.Exists(destination)) throw new IOException("O destino já existe; escolha outro caminho para preservar qualquer arquivo anterior.");
        var parent = Path.GetDirectoryName(destination);
        if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent)) throw new DirectoryNotFoundException("A pasta de destino da ISO não existe.");
        ValidateWindowsMedia(media);
        var temporary = Path.Combine(parent, $".{Path.GetFileNameWithoutExtension(destination)}.{Guid.NewGuid():N}.temporaria.iso");
        try
        {
            await _writer.CreateAsync(media, temporary, cancellationToken);
            if (!File.Exists(temporary) || new FileInfo(temporary).Length == 0) throw new InvalidDataException("O componente do Windows não gerou uma ISO válida.");
            var validation = await _inspector.ValidateAsync(temporary, cancellationToken);
            if (!validation.Valid || validation.Editions.Count == 0) throw new InvalidDataException("A ISO temporária não passou pela validação final de estrutura e edições.");
            var biosSource = FindBootFile(media, "boot\\etfsboot.com"); var efiSource = FindBootFile(media, "efi\\microsoft\\boot\\efisys.bin");
            if (biosSource is not null && !validation.HasBiosBoot || efiSource is not null && !validation.HasUefiBoot) throw new InvalidDataException("A ISO final não preservou os arquivos de inicialização BIOS/UEFI encontrados na origem.");
            File.Move(temporary, destination, false);
            _logger?.LogInformation("A ISO foi validada e publicada no destino escolhido.");
            return new(destination, validation.SizeBytes, validation.Sha256, validation.HasBiosBoot, validation.HasUefiBoot, validation.Editions);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static void ValidateWindowsMedia(string root)
    {
        var install = new[] { "sources", "x64\\sources", "x86\\sources", "arm64\\sources" }.Any(folder => File.Exists(Path.Combine(root, folder, "install.wim")) || File.Exists(Path.Combine(root, folder, "install.esd")));
        if (!install) throw new InvalidDataException("A mídia preparada não contém install.wim nem install.esd.");
        if (!File.Exists(Path.Combine(root, "setup.exe")) && !new[] { "x64", "x86", "arm64" }.Any(arch => File.Exists(Path.Combine(root, arch, "setup.exe")))) throw new InvalidDataException("A mídia preparada não contém setup.exe.");
        if (FindBootFile(root, "boot\\etfsboot.com") is null && FindBootFile(root, "efi\\microsoft\\boot\\efisys.bin") is null) throw new InvalidDataException("A mídia preparada não contém arquivos de inicialização BIOS ou UEFI.");
    }

    private static string? FindBootFile(string root, string relative)
    {
        var direct = Path.Combine(root, relative);
        if (File.Exists(direct)) return direct;
        foreach (var arch in new[] { "x64", "x86", "arm64" }) { var nested = Path.Combine(root, arch, relative); if (File.Exists(nested)) return nested; }
        return null;
    }
}
