using System.Text.RegularExpressions;

namespace YnixOS.Engine;

public sealed record ProvisionedAppPackage(string Name, string PackageName, string State);

/// <summary>Lists and changes provisioned AppX packages in a mounted offline Windows image.</summary>
public sealed class ProvisionedAppService(IDismCommandRunner? runner = null)
{
    private readonly IDismCommandRunner _runner = runner ?? new DismCommandRunner();

    public async Task<IReadOnlyList<ProvisionedAppPackage>> ListAsync(string mountDirectory, CancellationToken cancellationToken = default)
    {
        var mount = ValidateMount(mountDirectory);
        var result = await _runner.RunAsync(["/Image:" + mount, "/Get-ProvisionedAppxPackages", "/English"], cancellationToken: cancellationToken);
        if (result.ExitCode != 0) throw new InvalidOperationException($"O DISM não conseguiu listar os aplicativos provisionados (código {result.ExitCode}). {result.Output}");
        var packages = new List<ProvisionedAppPackage>();
        foreach (var block in Regex.Split(result.Output, @"\r?\n\s*\r?\n", RegexOptions.CultureInvariant))
        {
            string? name = null, packageName = null, state = null;
            foreach (var raw in block.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                var line = raw.Trim();
                var separator = line.IndexOf(':');
                if (separator < 1) continue;
                var key = line[..separator].Trim();
                var value = line[(separator + 1)..].Trim();
                if (key.Equals("PackageName", StringComparison.OrdinalIgnoreCase)) packageName = value;
                else if (key.Equals("DisplayName", StringComparison.OrdinalIgnoreCase)) name = value;
                else if (key.Equals("PackageState", StringComparison.OrdinalIgnoreCase)) state = value;
            }
            if (!string.IsNullOrWhiteSpace(packageName)) packages.Add(new(name ?? packageName, packageName, state ?? "Provisioned"));
        }
        return packages.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public async Task RemoveAsync(string mountDirectory, string packageName, CancellationToken cancellationToken = default)
    {
        var mount = ValidateMount(mountDirectory);
        if (string.IsNullOrWhiteSpace(packageName) || packageName.Length > 512 || packageName.Any(char.IsControl)) throw new ArgumentException("O nome do pacote provisionado é inválido.", nameof(packageName));
        var result = await _runner.RunAsync(["/Image:" + mount, "/Remove-ProvisionedAppxPackage", "/PackageName:" + packageName, "/English"], cancellationToken: cancellationToken);
        if (result.ExitCode != 0) throw new InvalidOperationException($"O DISM não conseguiu remover o pacote (código {result.ExitCode}). {result.Output}");
    }

    public async Task AddAsync(string mountDirectory, string packagePath, IReadOnlyList<string>? dependencyPaths = null, string? licensePath = null, CancellationToken cancellationToken = default)
    {
        var mount = ValidateMount(mountDirectory);
        var package = ValidatePackagePath(packagePath, "Pacote");
        var arguments = new List<string> { "/Image:" + mount, "/Add-ProvisionedAppxPackage", "/PackagePath:" + package };
        foreach (var dependency in dependencyPaths ?? []) arguments.Add("/DependencyPackagePath:" + ValidatePackagePath(dependency, "Dependência"));
        if (!string.IsNullOrWhiteSpace(licensePath))
        {
            var license = Path.GetFullPath(licensePath);
            if (!File.Exists(license) || !Path.GetExtension(license).Equals(".xml", StringComparison.OrdinalIgnoreCase)) throw new FileNotFoundException("O arquivo de licença XML selecionado não existe ou não é XML.", license);
            arguments.Add("/LicensePath:" + license);
        }
        else arguments.Add("/SkipLicense");
        arguments.Add("/English");
        var result = await _runner.RunAsync(arguments, cancellationToken: cancellationToken);
        if (result.ExitCode != 0) throw new InvalidOperationException($"O DISM não conseguiu adicionar o pacote (código {result.ExitCode}). {result.Output}");
    }

    private static string ValidateMount(string mountDirectory)
    {
        var mount = Path.GetFullPath(mountDirectory);
        if (!Directory.Exists(mount)) throw new DirectoryNotFoundException("A pasta da imagem montada não existe.");
        var windows = Path.Combine(mount, "Windows");
        if (!Directory.Exists(windows)) throw new InvalidDataException("A pasta selecionada não contém uma imagem Windows montada.");
        return mount;
    }

    private static string ValidatePackagePath(string path, string label)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full)) throw new FileNotFoundException($"{label} não encontrado.", full);
        var extension = Path.GetExtension(full);
        if (!new[] { ".appx", ".msix", ".appxbundle", ".msixbundle" }.Contains(extension, StringComparer.OrdinalIgnoreCase)) throw new InvalidDataException($"{label}: selecione um arquivo APPX, MSIX ou pacote bundle.");
        return full;
    }
}
