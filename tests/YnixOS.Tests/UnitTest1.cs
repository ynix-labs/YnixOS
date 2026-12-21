using System.Text.Json;
using Xunit;
using YnixOS.Core;
using YnixOS.Engine;

namespace YnixOS.Tests;
public class ProfileValidationTests
{
    [Fact] public async Task StructuralIsoCheckDoesNotComputeHash()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"ynix-structure-{Guid.NewGuid():N}"); Directory.CreateDirectory(directory);
        var source = Path.Combine(directory, "source.iso");
        try
        {
            var bytes = new byte[32775]; bytes[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(bytes, 32769); bytes[32774] = 1;
            await File.WriteAllBytesAsync(source, bytes);
            var info = await new ImageInspector().InspectStructureAsync(source);
            Assert.Empty(info.Issues); Assert.Equal(bytes.Length, info.SizeBytes); Assert.Empty(info.Sha256);
            var fullInspection = await new ImageInspector().InspectAsync(source);
            Assert.Equal(64, fullInspection.Sha256.Length);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact] public void AcceptsSafeProfile() { var p = new CustomizationProfile("clean-everyday", "Uso diário", 1, "Perfil conservador", "SEGURO", [], [], ["Windows Update"]); Assert.Empty(ProfileValidator.Validate(p)); }
    [Fact] public void AcceptsLocalizedAdvancedRiskValue() { var p = new CustomizationProfile("avancado", "Avançado", 1, "", "AVANÇADO", [], [], []); Assert.Empty(ProfileValidator.Validate(p)); }
    [Fact] public void AcceptsLegacyEnglishRiskValue() { var p = new CustomizationProfile("legacy", "Compatibilidade", 1, "", "SAFE", [], [], []); Assert.Empty(ProfileValidator.Validate(p)); }
    [Fact] public void RejectsProtectedComponentRemoval() { var p = new CustomizationProfile("bad", "Inválido", 1, "", "SEGURO", ["Windows Defender"], [], []); Assert.Contains(ProfileValidator.Validate(p), x => x.Code == "profile.protected"); }
    [Fact] public void RejectsLocalizedProtectedComponentRemoval() { var p = new CustomizationProfile("bad", "Inválido", 1, "", "SEGURO", ["Drivers essenciais"], [], []); Assert.Contains(ProfileValidator.Validate(p), x => x.Code == "profile.protected"); }
    [Fact] public void RejectsSecurityAndSecureBootChangesByExactName() { var firewall = new CustomizationProfile("bad", "Inválido", 1, "", "SEGURO", ["Firewall do Windows"], [], []); var secureBoot = firewall with { Applications = ["Secure Boot"] }; Assert.Contains(ProfileValidator.Validate(firewall), x => x.Code == "profile.protected"); Assert.Contains(ProfileValidator.Validate(secureBoot), x => x.Code == "profile.protected"); }
    [Fact] public void AcceptsCataloguedLocaleSettingsAndRejectsUnknownDuplicateAndInvalidValues() { var p = new CustomizationProfile("locale", "Idioma", 1, "", "SEGURO", [], ["Idioma=pt-BR", "Região=pt-BR", "Teclado=0416:00000416", "FusoHorário=E. South America Standard Time", "Arquitetura=x64"], []); Assert.Empty(ProfileCustomizationService.ValidateProfile(p)); var unknown = p with { Settings = ["DisablePrivacy=true"] }; Assert.Contains(ProfileCustomizationService.ValidateProfile(unknown), x => x.Code == "profile.setting-unsupported"); var duplicate = p with { Settings = ["Idioma=pt-BR", "idioma=en-US"] }; Assert.Contains(ProfileCustomizationService.ValidateProfile(duplicate), x => x.Code == "profile.setting-duplicate"); var invalidValue = p with { Settings = ["Idioma=xx-INVALID"] }; Assert.Contains(ProfileCustomizationService.ValidateProfile(invalidValue), x => x.Code == "profile.setting-value"); }
    [Fact] public void RejectsUncataloguedApplications() { var p = new CustomizationProfile("bad", "Inválido", 1, "", "SEGURO", ["Contoso.App"], [], []); Assert.Contains(ProfileValidator.Validate(p), x => x.Code == "profile.catalog-unavailable"); }
    [Fact] public void RejectsUnknownRiskAndUnsafeId() { var p = new CustomizationProfile("../bad", "Bad", 0, "", "UNKNOWN", [], [], []); Assert.True(ProfileValidator.Validate(p).Count >= 3); }
    [Fact] public async Task DryRunDoesNotProceedForMissingInputs() { var p = new CustomizationProfile("safe", "Seguro", 1, "", "SEGURO", [], [], []); Assert.False((await new DryRunService().PlanAsync(p, null, null)).CanProceed); }
    [Fact] public async Task DryRunListsRequestedChangesAndRequiredProtections()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"ynix-plan-{Guid.NewGuid():N}"); Directory.CreateDirectory(directory);
        var source = Path.Combine(directory, "origem.iso"); var data = new byte[32775]; data[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(data, 32769); data[32774] = 1; await File.WriteAllBytesAsync(source, data);
        try
        {
            var profile = new CustomizationProfile("plano", "Plano", 1, "", "SEGURO", ["Contoso.App"], ["configuracao-experimental"], ["Proteção definida no perfil"]);
            var report = await new DryRunService().PlanAsync(profile, source, Path.Combine(directory, "saida.iso"));
            Assert.Contains("Contoso.App", report.RequestedApplications); Assert.Contains("configuracao-experimental", report.RequestedSettings);
            Assert.Contains("Microsoft Defender", report.ProtectedComponents); Assert.Contains("Drivers essenciais", report.ProtectedComponents);
            Assert.Contains("Firewall do Windows", report.ProtectedComponents); Assert.Contains("Inicialização segura (Secure Boot)", report.ProtectedComponents);
            Assert.Contains("Proteção definida no perfil", report.ProtectedComponents); Assert.Contains(report.Issues, x => x.Code == "profile.catalog-unavailable");
            Assert.Contains(report.Issues, x => x.Code == "profile.setting-format");
        }
        finally { Directory.Delete(directory, true); }
    }
    [Fact] public async Task RejectsInvalidProfilePath() { var result = await new ProfileService().LoadAsync("invalid\0path"); Assert.Null(result.Profile); Assert.Contains(result.Issues, x => x.Code == "profile.path"); }
    [Fact] public async Task LoadsAndValidatesLocalizedProfileFile() { var path = Path.Combine(Path.GetTempPath(), $"ynix-profile-{Guid.NewGuid():N}.json"); try { await File.WriteAllTextAsync(path, """{"id":"unit","name":"Teste","version":1,"description":"perfil de teste","riskLevel":"SEGURO","applications":[],"settings":[],"protectedComponents":[]}"""); var result = await new ProfileService().LoadAsync(path); Assert.NotNull(result.Profile); Assert.Empty(result.Issues); } finally { File.Delete(path); } }
    [Fact] public async Task DryRunReportsIsoAndMissingAdkTool() { var dir = Path.Combine(Path.GetTempPath(), $"ynix-dry-{Guid.NewGuid():N}"); Directory.CreateDirectory(dir); var source = Path.Combine(dir, "source.iso"); try { var bytes = new byte[32775]; bytes[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(bytes, 32769); bytes[32774] = 1; await File.WriteAllBytesAsync(source, bytes); var p = new CustomizationProfile("safe", "Seguro", 1, "", "SEGURO", [], [], []); var report = await new DryRunService().PlanAsync(p, source, Path.Combine(dir, "output.iso")); Assert.Contains(report.Issues, x => x.Code == "tool.missing.oscdimg"); Assert.False(report.CanProceed); } finally { Directory.Delete(dir, true); } }
}
public class ProfileManagementTests
{
    private static CustomizationProfile Example(string id = "base", string name = "Perfil base") => new(id, name, 1, "Descrição de teste", "SEGURO", [], ["Idioma=pt-BR"], ["Microsoft Defender"]);

    [Fact] public async Task ImportsValidatedProfileWithoutOverwriting()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-profile-import-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var source = Path.Combine(root, "externo.json"); var destination = Path.Combine(root, "perfis");
        try
        {
            await File.WriteAllTextAsync(source, JsonSerializer.Serialize(Example()));
            var service = new ProfileService(); var imported = await service.ImportAsync(source, destination);
            var loaded = await service.LoadAsync(imported);
            Assert.Equal("base", loaded.Profile?.Id); Assert.Empty(loaded.Issues);
            await Assert.ThrowsAsync<IOException>(() => service.ImportAsync(source, destination));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact] public async Task ExportAndDuplicateCreateNewValidatedJsonFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-profile-copy-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var source = Path.Combine(root, "base.json");
        try
        {
            await File.WriteAllTextAsync(source, JsonSerializer.Serialize(Example()));
            var service = new ProfileService();
            var exported = await service.ExportAsync(source, Path.Combine(root, "exportado.json"));
            var duplicated = await service.DuplicateAsync(source, "perfil-copia", "Perfil Copiado", root);
            var exportResult = await service.LoadAsync(exported); var duplicateResult = await service.LoadAsync(duplicated);
            Assert.Empty(exportResult.Issues); Assert.Equal("perfil-copia", duplicateResult.Profile?.Id); Assert.Equal("Perfil Copiado", duplicateResult.Profile?.Name); Assert.Empty(duplicateResult.Issues);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact] public async Task ComparesSupportedSettingsAndRejectsInvalidExternalProfile()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-profile-compare-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var first = Path.Combine(root, "primeiro.json"); var second = Path.Combine(root, "segundo.json"); var invalid = Path.Combine(root, "invalido.json");
        try
        {
            await File.WriteAllTextAsync(first, JsonSerializer.Serialize(Example()));
            await File.WriteAllTextAsync(second, JsonSerializer.Serialize(Example("segundo", "Perfil dois") with { Settings = ["Idioma=en-US"] }));
            await File.WriteAllTextAsync(invalid, "{\"id\":\"invalido\",\"name\":\"Inválido\",\"version\":1,\"riskLevel\":\"SEGURO\",\"applications\":[\"Contoso.App\"],\"settings\":[],\"protectedComponents\":[]}");
            var service = new ProfileService(); var changes = await service.CompareAsync(first, second);
            Assert.Contains(changes, item => item.Contains("Idioma=pt-BR", StringComparison.Ordinal));
            Assert.Contains(changes, item => item.Contains("Idioma=en-US", StringComparison.Ordinal));
            await Assert.ThrowsAsync<InvalidDataException>(() => service.ImportAsync(invalid, root));
        }
        finally { Directory.Delete(root, true); }
    }
}
public class ToolDetectionTests { [Fact] public void ReportsRequiredToolsWithoutThrowing() { var tools = ToolDetector.Detect(); Assert.Contains(tools, x => x.Name == "DISM"); Assert.Contains(tools, x => x.Name == "oscdimg"); } }
public class DismOutputTests
{
    [Fact] public void ParsesImageIndicesAndMetadata() { var result = DismImageInspector.ParseEnglishOutput("Deployment Image Servicing and Management tool\nIndex : 1\nName : Windows 11 Pro\nDescription : Windows 11 Pro\nSize : 15.000.000.000 bytes\nArchitecture : x64\nEdition : Professional\nVersion : 10.0.26100\nIndex : 2\nName : Windows 11 Home\n"); Assert.Equal(2, result.Count); Assert.Equal("Windows 11 Pro", result[0].Name); Assert.Equal(15000000000, result[0].SizeBytes); Assert.Equal("x64", result[0].Architecture); Assert.Equal("Professional", result[0].Edition); Assert.Equal("10.0.26100", result[0].Version); }
    [Fact] public void MissingImageNameUsesPortugueseFallback() { var result = DismImageInspector.ParseEnglishOutput("Index : 1\nEdition : Professional\n"); Assert.Equal("Desconhecido", Assert.Single(result).Name); }
    [Fact] public async Task IsoInspectorChecksPvdAtRequiredSectorAndHashes() { var path = Path.Combine(Path.GetTempPath(), $"ynix-{Guid.NewGuid():N}.iso"); try { var data = new byte[32775]; data[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(data, 32769); data[32774] = 1; await File.WriteAllBytesAsync(path, data); var info = await new ImageInspector().InspectAsync(path); Assert.Empty(info.Issues); Assert.Equal(64, info.Sha256.Length); Assert.False(info.HasInstallImage); } finally { File.Delete(path); } }
    [Fact] public async Task IsoInspectorAcceptsUdfRecognitionSequence()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ynix-udf-{Guid.NewGuid():N}.iso");
        try
        {
            var data = new byte[19 * 2048];
            System.Text.Encoding.ASCII.GetBytes("BEA01").CopyTo(data, 16 * 2048 + 1);
            System.Text.Encoding.ASCII.GetBytes("NSR03").CopyTo(data, 17 * 2048 + 1);
            System.Text.Encoding.ASCII.GetBytes("TEA01").CopyTo(data, 18 * 2048 + 1);
            await File.WriteAllBytesAsync(path, data);
            var info = await new ImageInspector().InspectAsync(path);
            Assert.Empty(info.Issues);
        }
        finally { File.Delete(path); }
    }
}
public class UnattendTests
{
    private static readonly UnattendOptions Valid = new("en-US", "en-US", "0409:00000409", "Pacific Standard Time", "YNIX-LAB", "x64");
    private sealed class MediaProvider(string root) : IIsoMediaProvider
    {
        public bool Desmontada { get; private set; }
        public Task<string> MountReadOnlyAsync(string isoPath, CancellationToken cancellationToken = default) => Task.FromResult(root);
        public Task DismountAsync(string isoPath, CancellationToken cancellationToken = default) { Desmontada = true; return Task.CompletedTask; }
    }
    [Fact] public void GeneratesStructurallyValidPasswordFreeAnswerFile() { var service = new UnattendService(); var xml = service.Generate(Valid); var result = service.Validate(xml); Assert.True(result.IsValid); Assert.DoesNotContain("Password", xml, StringComparison.OrdinalIgnoreCase); Assert.Contains("YNIX-LAB", xml); }
    [Fact] public void RejectsInvalidLocaleTimezoneAndName() { var service = new UnattendService(); Assert.Throws<ArgumentException>(() => service.Generate(Valid with { UiLanguage = "not-a-locale", ComputerName = "bad name" })); }
    [Fact] public void RejectsCredentialElementsAndExternalEntities() { var service = new UnattendService(); var unsafeXml = """<!DOCTYPE x [<!ENTITY e SYSTEM "file:///C:/Windows/win.ini">]><unattend xmlns="urn:schemas-microsoft-com:unattend"><Password>&e;</Password></unattend>"""; Assert.False(service.Validate(unsafeXml).IsValid); }
    [Fact] public void RejectsUnsupportedCommandsFromExternalAnswerFile() { var service = new UnattendService(); var xml = service.Generate(Valid).Replace("<TimeZone>Pacific Standard Time</TimeZone>", "<TimeZone>Pacific Standard Time</TimeZone><RunSynchronousCommand><Path>cmd.exe</Path></RunSynchronousCommand>"); var result = service.Validate(xml); Assert.False(result.IsValid); Assert.Contains(result.Errors, x => x.Contains("fora da etapa", StringComparison.OrdinalIgnoreCase) || x.Contains("não corresponde", StringComparison.OrdinalIgnoreCase)); }
    [Fact] public async Task AppliesValidatedAnswerFileToMediaRootWithoutOverwriting()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-media-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var answer = Path.Combine(root, "resposta.xml"); var workspaceRoot = Path.Combine(root, "isolado"); var sourceRoot = Path.Combine(root, "fonte"); Directory.CreateDirectory(sourceRoot);
        var iso = Path.Combine(root, "origem.iso"); var bytes = new byte[32775]; bytes[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(bytes, 32769); bytes[32774] = 1; await File.WriteAllBytesAsync(iso, bytes);
        await File.WriteAllTextAsync(Path.Combine(sourceRoot, "setup.exe"), "setup"); Directory.CreateDirectory(Path.Combine(sourceRoot, "sources")); await File.WriteAllTextAsync(Path.Combine(sourceRoot, "sources", "install.esd"), "esd"); var provider = new MediaProvider(sourceRoot);
        try
        {
            await File.WriteAllTextAsync(answer, new UnattendService().Generate(Valid));
            var prepared = await new IsoWorkspaceService(workspaceRoot, provider).CreateFromIsoAsync(iso);
            Assert.True(provider.Desmontada); Assert.True(File.Exists(Path.Combine(prepared.MediaRoot, "setup.exe")));
            var service = new UnattendMediaService(workspaceRoot: workspaceRoot); var placed = await service.ApplyAsync(prepared.MediaRoot, answer);
            Assert.Equal("autounattend.xml", Path.GetFileName(placed.FilePath)); Assert.True(File.Exists(placed.FilePath)); Assert.Equal(64, placed.Sha256.Length);
            await Assert.ThrowsAsync<IOException>(() => service.ApplyAsync(prepared.MediaRoot, answer));
        }
        finally { Directory.Delete(root, true); }
    }
}

public class ProfileCustomizationTests
{
    [Fact] public void ReportsEffectiveDefaultsAndOptionalComputerName()
    {
        var profile = new CustomizationProfile("default", "Padrão", 1, "", "SEGURO", [], [], []);
        Assert.Equal(new[] { "Idioma=pt-BR", "Região=pt-BR", "Teclado=0416:00000416", "FusoHorário=E. South America Standard Time", "Arquitetura=x64" }, ProfileCustomizationService.GetEffectiveSettings(profile));
        var named = profile with { Settings = ["NomeComputador=YNIX-TESTE"] };
        Assert.Equal(new[] { "Idioma=pt-BR", "Região=pt-BR", "Teclado=0416:00000416", "FusoHorário=E. South America Standard Time", "NomeComputador=YNIX-TESTE", "Arquitetura=x64" }, ProfileCustomizationService.GetEffectiveSettings(named));
    }

    [Fact] public async Task AppliesCataloguedProfileSettingsAsValidatedAutounattendToMedia()
    {
        var workspace = Path.Combine(Path.GetTempPath(), $"ynix-profile-work-{Guid.NewGuid():N}"); var root = Path.Combine(workspace, "midia"); Directory.CreateDirectory(root);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, ".ynixos-workspace.json"), JsonSerializer.Serialize(new IsoWorkspaceManifest(1, "origem.iso", new string('A', 64), DateTimeOffset.UtcNow, "preparada")));
            var profile = new CustomizationProfile("ptbr", "Português do Brasil", 1, "", "SEGURO", [], ["Idioma=pt-BR", "Região=pt-BR", "Teclado=0416:00000416", "FusoHorário=E. South America Standard Time", "NomeComputador=YNIX-TESTE", "Arquitetura=x64"], []);
            var service = new ProfileCustomizationService(media: new UnattendMediaService(workspaceRoot: workspace));
            var applied = await service.ApplyAsync(profile, root);
            var xml = await File.ReadAllTextAsync(applied.FilePath);
            Assert.Contains("pt-BR", xml); Assert.Contains("0416:00000416", xml); Assert.Contains("E. South America Standard Time", xml); Assert.Contains("YNIX-TESTE", xml);
            Assert.True(new UnattendService().Validate(xml).IsValid); Assert.Equal(64, applied.Sha256.Length);
            await Assert.ThrowsAsync<IOException>(() => service.ApplyAsync(profile, root));
        }
        finally { Directory.Delete(workspace, true); }
    }
    [Fact] public async Task RejectsInvalidCatalogValuesBeforeChangingMedia()
    {
        var workspace = Path.Combine(Path.GetTempPath(), $"ynix-profile-invalid-{Guid.NewGuid():N}"); var root = Path.Combine(workspace, "midia"); Directory.CreateDirectory(root);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, ".ynixos-workspace.json"), JsonSerializer.Serialize(new IsoWorkspaceManifest(1, "origem.iso", new string('A', 64), DateTimeOffset.UtcNow, "preparada")));
            var profile = new CustomizationProfile("bad", "Inválido", 1, "", "SEGURO", [], ["Idioma=xx-INVALID"], []);
            await Assert.ThrowsAsync<InvalidDataException>(() => new ProfileCustomizationService(media: new UnattendMediaService(workspaceRoot: workspace)).ApplyAsync(profile, root));
            Assert.False(File.Exists(Path.Combine(root, "autounattend.xml")));
        }
        finally { Directory.Delete(workspace, true); }
    }
}
public class UsbFolderWorkspaceTests
{
    [Fact] public async Task PreparesUsbInstallationFolderAsVerifiedManagedCopy()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-usb-folder-{Guid.NewGuid():N}");
        var source = Path.Combine(root, "pendrive", "x64"); var workspace = Path.Combine(root, "trabalho");
        Directory.CreateDirectory(Path.Combine(source, "sources")); Directory.CreateDirectory(Path.Combine(source, "boot"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(source, "setup.exe"), "instalador de teste");
            await File.WriteAllTextAsync(Path.Combine(source, "sources", "install.esd"), "imagem de teste");
            await File.WriteAllTextAsync(Path.Combine(source, "boot", "etfsboot.com"), "boot de teste");
            var result = await new IsoWorkspaceService(workspaceRoot: workspace).CreateFromDirectoryAsync(source);
            var manifest = await IsoWorkspaceService.ValidateWorkspaceAsync(result.MediaRoot, workspace);
            Assert.Equal(Path.GetFullPath(source), manifest.SourceIso);
            await using var sourceImage = File.OpenRead(Path.Combine(source, "sources", "install.esd"));
            Assert.Equal(Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(sourceImage)), manifest.SourceSha256);
            Assert.Equal(await File.ReadAllTextAsync(Path.Combine(source, "sources", "install.esd")), await File.ReadAllTextAsync(Path.Combine(result.MediaRoot, "sources", "install.esd")));
            Assert.True(File.Exists(Path.Combine(source, "setup.exe")));
            Assert.True(File.Exists(Path.Combine(result.MediaRoot, "boot", "etfsboot.com")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact] public async Task RejectsIncompleteUsbFolderWithoutLeavingWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-usb-invalid-{Guid.NewGuid():N}"); var source = Path.Combine(root, "pendrive"); var workspace = Path.Combine(root, "trabalho");
        Directory.CreateDirectory(source); Directory.CreateDirectory(workspace);
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => new IsoWorkspaceService(workspaceRoot: workspace).CreateFromDirectoryAsync(source));
            Assert.Empty(Directory.EnumerateDirectories(workspace));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact] public async Task RejectsWorkspaceNestedInsideUsbSourceBeforeCopying()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-usb-nested-{Guid.NewGuid():N}"); var source = Path.Combine(root, "pendrive"); var workspace = Path.Combine(source, "trabalho");
        Directory.CreateDirectory(Path.Combine(source, "sources")); Directory.CreateDirectory(Path.Combine(source, "boot"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(source, "setup.exe"), "instalador");
            await File.WriteAllTextAsync(Path.Combine(source, "sources", "install.esd"), "imagem");
            await File.WriteAllTextAsync(Path.Combine(source, "boot", "etfsboot.com"), "boot");
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new IsoWorkspaceService(workspaceRoot: workspace).CreateFromDirectoryAsync(source));
            Assert.False(Directory.Exists(workspace));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact] public async Task RejectsWorkspaceManifestWithNonHexSha256()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-usb-manifest-{Guid.NewGuid():N}"); var media = Path.Combine(root, "trabalho", "midia"); Directory.CreateDirectory(media);
        try
        {
            var manifest = new IsoWorkspaceManifest(1, "origem", new string('Z', 64), DateTimeOffset.UtcNow, "preparada");
            await File.WriteAllTextAsync(Path.Combine(media, ".ynixos-workspace.json"), JsonSerializer.Serialize(manifest));
            await Assert.ThrowsAsync<InvalidDataException>(() => IsoWorkspaceService.ValidateWorkspaceAsync(media, Path.Combine(root, "trabalho")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
public class StructuredLogTests
{
    [Fact] public async Task WritesStructuredJsonAndRotatesWithinRetention() { var dir = Path.Combine(Path.GetTempPath(), $"ynix-logs-{Guid.NewGuid():N}"); try { var logger = new StructuredFileLogger(dir, 1024, 2); var entry = new OperationLogEntry(DateTimeOffset.UtcNow, "build", "test", "operation", 0, 10, "success", null, []); for (var i = 0; i < 40; i++) await logger.WriteAsync(entry); Assert.True(File.Exists(Path.Combine(dir, "operations.jsonl"))); Assert.True(File.Exists(Path.Combine(dir, "operations.1.jsonl"))); Assert.True(File.Exists(Path.Combine(dir, "operations.2.jsonl"))); Assert.False(File.Exists(Path.Combine(dir, "operations.3.jsonl"))); var first = File.ReadLines(Path.Combine(dir, "operations.jsonl")).First(); Assert.Equal("operation", JsonDocument.Parse(first).RootElement.GetProperty("Operation").GetString()); } finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); } }
}

public class UnattendFileTests
{
    [Fact] public async Task GeneratesBrazilianPortugueseXmlWithoutOverwritingAndValidatesBeforeSaving()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"ynix-answer-{Guid.NewGuid():N}");
        try
        {
            var options = new UnattendOptions("pt-BR", "pt-BR", "0416:00000416", "E. South America Standard Time", "YNIX-PTBR", "x64");
            var service = new UnattendFileService();
            var first = await service.GenerateAsync(options, directory);
            var second = await service.GenerateAsync(options, directory);
            var xml = await File.ReadAllTextAsync(first.FilePath);
            Assert.NotEqual(first.FilePath, second.FilePath);
            Assert.True(first.SizeBytes > 0);
            Assert.Equal(64, first.Sha256.Length);
            Assert.True(new UnattendService().Validate(xml).IsValid);
            Assert.Contains("pt-BR", xml);
            Assert.Contains("0416:00000416", xml);
            Assert.Contains("YNIX-PTBR", xml);
            Assert.Empty(Directory.EnumerateFiles(directory, "*.tmp"));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}

public class ImageMountLifecycleTests
{
    [Fact] public void RejectsWorkFolderOnTheRemovableSourceDrive()
    {
        Assert.Throws<UnauthorizedAccessException>(() => ImageMountService.EnsureWorkspaceIsSeparateFromRemovableSource(@"D:\x64\sources\install.esd", @"D:\YnixOS-work", DriveType.Removable));
        ImageMountService.EnsureWorkspaceIsSeparateFromRemovableSource(@"D:\x64\sources\install.esd", @"C:\YnixOS-work", DriveType.Removable);
    }

    private sealed class AdminProbe(bool allowed) : IAdministratorProbe { public bool IsAdministrator() => allowed; }
    private sealed class MetadataInspector : IDismImageInspector
    {
        public Task<DismImageInfo> InspectAsync(string imagePath, TimeSpan? timeout = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DismImageInfo(imagePath, Path.GetExtension(imagePath).TrimStart('.').ToUpperInvariant(), [new ImageEdition(1, "Windows 10 Pro", "Windows 10 Pro", 16, null, null, null)]));
    }
    private sealed class RecordingRunner : IDismCommandRunner
    {
        public List<IReadOnlyList<string>> Calls { get; } = [];
        public Task<DismCommandResult> RunAsync(IReadOnlyList<string> arguments, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
        {
            Calls.Add(arguments.ToArray());
            if (arguments.Contains("/Get-MountedImageInfo"))
            {
                var mount = Calls.Last(c => c.Contains("/Mount-Image"));
                var mountPath = mount.Single(x => x.StartsWith("/MountDir:", StringComparison.Ordinal))[10..];
                var imagePath = mount.Single(x => x.StartsWith("/ImageFile:", StringComparison.Ordinal))[11..];
                return Task.FromResult(new DismCommandResult(0, $"Index : 1\nMount Dir : {mountPath}\nImage File : {imagePath}"));
            }
            return Task.FromResult(new DismCommandResult(0, "Concluído."));
        }
    }

    [Fact] public async Task MountCopiesOriginalAndDiscardRemovesOnlyWorkingCopy()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-mount-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var source = Path.Combine(root, "original.wim"); await File.WriteAllBytesAsync(source, [1, 2, 3, 4]);
        var runner = new RecordingRunner(); var service = new ImageMountService(runner, new AdminProbe(true), new MetadataInspector());
        try
        {
            var session = await service.PrepareAndMountAsync(source, 1, root);
            Assert.NotEqual(source, session.WorkingImagePath); Assert.True(File.Exists(session.WorkingImagePath)); Assert.Equal(new byte[] { 1, 2, 3, 4 }, await File.ReadAllBytesAsync(source));
            Assert.Contains(runner.Calls[0], x => x.StartsWith("/ImageFile:", StringComparison.Ordinal));
            await session.DescartarAsync();
            Assert.Equal(MountedImageState.Descartada, session.State); Assert.False(Directory.Exists(session.JobDirectory));
            Assert.Contains("/Discard", runner.Calls[1]); Assert.True(File.Exists(source));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact] public async Task CommitKeepsOnlyConfirmedWorkingImage()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-commit-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var source = Path.Combine(root, "original.wim"); await File.WriteAllBytesAsync(source, [5, 6, 7]);
        var runner = new RecordingRunner(); var service = new ImageMountService(runner, new AdminProbe(true), new MetadataInspector());
        try
        {
            var session = await service.PrepareAndMountAsync(source, 1, root);
            await session.ConfirmarAsync();
            Assert.Equal(MountedImageState.Confirmada, session.State); Assert.True(File.Exists(session.WorkingImagePath)); Assert.False(Directory.Exists(session.MountDirectory));
            Assert.Contains("/Commit", runner.Calls[1]); Assert.Contains("/CheckIntegrity", runner.Calls[1]);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact] public async Task RecoversMountedSessionOnlyAfterDismConfirmsExactPaths()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-recover-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var source = Path.Combine(root, "original.wim"); await File.WriteAllBytesAsync(source, [2, 4, 6]);
        var runner = new RecordingRunner(); var service = new ImageMountService(runner, new AdminProbe(true), new MetadataInspector());
        try
        {
            var original = await service.PrepareAndMountAsync(source, 1, root);
            var recovered = await new ImageMountService(runner, new AdminProbe(true), new MetadataInspector()).RecoverAsync(original.JobDirectory);
            Assert.Equal(original.MountDirectory, recovered.MountDirectory); Assert.Equal(MountedImageState.Montada, recovered.State);
            await recovered.DescartarAsync(); Assert.Equal(MountedImageState.Descartada, recovered.State);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact] public async Task RejectsNonAdministratorBeforeCreatingWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-reject-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var esd = Path.Combine(root, "install.esd"); await File.WriteAllBytesAsync(esd, [1]);
        try
        {
            var denied = new ImageMountService(new RecordingRunner(), new AdminProbe(false), new MetadataInspector());
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => denied.PrepareAndMountAsync(esd, 1, root));
            Assert.Single(Directory.EnumerateFiles(root));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact] public async Task ExportsEsdIndexToTemporaryWimThenMountsOnlyTheCopy()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-esd-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var source = Path.Combine(root, "install.esd"); await File.WriteAllBytesAsync(source, [9, 8, 7]);
        var runner = new RecordingRunner(); var service = new ImageMountService(runner, new AdminProbe(true), new MetadataInspector());
        try
        {
            var session = await service.PrepareAndMountAsync(source, 1, root);
            Assert.Contains("/Export-Image", runner.Calls[0]); Assert.Contains("/Compress:max", runner.Calls[0]);
            Assert.Contains("/Mount-Image", runner.Calls[1]); Assert.Contains("/Index:1", runner.Calls[1]);
            Assert.Equal(new byte[] { 9, 8, 7 }, await File.ReadAllBytesAsync(source));
            await session.DescartarAsync();
        }
        finally { Directory.Delete(root, true); }
    }
}

public class IsoBuildTests
{
    private sealed class Provider(string sourceRoot) : IIsoMediaProvider
    {
        public Task<string> MountReadOnlyAsync(string isoPath, CancellationToken cancellationToken = default) => Task.FromResult(sourceRoot);
        public Task DismountAsync(string isoPath, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
    private sealed class Inspector : IFinalIsoInspector
    {
        public Task<IsoBuildValidationResult> ValidateAsync(string isoPath, CancellationToken cancellationToken = default) => Task.FromResult(new IsoBuildValidationResult(true, new FileInfo(isoPath).Length, new string('A', 64), true, true, ["Windows 10 Pro"]));
    }
    private sealed class RejectingInspector : IFinalIsoInspector
    {
        public Task<IsoBuildValidationResult> ValidateAsync(string isoPath, CancellationToken cancellationToken = default) => Task.FromResult(new IsoBuildValidationResult(false, new FileInfo(isoPath).Length, new string('A', 64), false, false, ["Windows 10 Pro"]));
    }
    private sealed class Runner : IOscdimgRunner
    {
        public IReadOnlyList<string>? Arguments { get; private set; }
        public Task<OscdimgRunResult> RunAsync(string executable, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
        {
            Arguments = arguments.ToArray(); var destination = arguments[^1]; var bytes = new byte[32775]; bytes[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(bytes, 32769); bytes[32774] = 1; File.WriteAllBytes(destination, bytes);
            return Task.FromResult(new OscdimgRunResult(0, "Concluído."));
        }
    }

    [Fact] public void BuildsArgumentListForDualBootAndUdfWithoutShellStringConcatenation()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-bootargs-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "boot")); Directory.CreateDirectory(Path.Combine(root, "efi", "microsoft", "boot"));
            File.WriteAllText(Path.Combine(root, "boot", "etfsboot.com"), "bios"); File.WriteAllText(Path.Combine(root, "efi", "microsoft", "boot", "efisys.bin"), "uefi");
            var args = IsoBuildService.CreateArguments(root, Path.Combine(root, "saida com espaço.iso"), Path.Combine(root, "ordem.txt"));
            Assert.Contains("-u2", args); Assert.Contains("-udfver102", args); Assert.Contains(args, x => x.StartsWith("-bootdata:2#p0,e,b", StringComparison.Ordinal) && x.Contains("#pEF,e,b", StringComparison.Ordinal));
            Assert.Contains(args, x => x.StartsWith("-yo", StringComparison.Ordinal)); Assert.EndsWith("saida com espaço.iso", args[^1], StringComparison.Ordinal);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact] public async Task BuildsValidatesAndPublishesNewIsoFromManagedWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ynix-build-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
        var sourceRoot = Path.Combine(root, "origem-arquivos"); Directory.CreateDirectory(sourceRoot);
        Directory.CreateDirectory(Path.Combine(sourceRoot, "sources")); Directory.CreateDirectory(Path.Combine(sourceRoot, "boot")); Directory.CreateDirectory(Path.Combine(sourceRoot, "efi", "microsoft", "boot"));
        await File.WriteAllTextAsync(Path.Combine(sourceRoot, "setup.exe"), "setup"); await File.WriteAllTextAsync(Path.Combine(sourceRoot, "sources", "install.wim"), "wim");
        await File.WriteAllTextAsync(Path.Combine(sourceRoot, "sources", "boot.wim"), "boot"); await File.WriteAllTextAsync(Path.Combine(sourceRoot, "boot", "etfsboot.com"), "bios"); await File.WriteAllTextAsync(Path.Combine(sourceRoot, "efi", "microsoft", "boot", "efisys.bin"), "uefi");
        var sourceIso = Path.Combine(root, "origem.iso"); var pvd = new byte[32775]; pvd[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(pvd, 32769); pvd[32774] = 1; await File.WriteAllBytesAsync(sourceIso, pvd);
        var workspaceRoot = Path.Combine(root, "trabalho"); var media = await new IsoWorkspaceService(workspaceRoot, new Provider(sourceRoot)).CreateFromIsoAsync(sourceIso);
        var runner = new Runner(); var output = Path.Combine(root, "resultado.iso"); var fakeOscdimg = Path.Combine(root, "oscdimg.exe"); await File.WriteAllTextAsync(fakeOscdimg, "stub");
        try
        {
            var result = await new IsoBuildService(runner, new Inspector(), fakeOscdimg, workspaceRoot).BuildAsync(media.MediaRoot, output);
            Assert.True(File.Exists(output)); Assert.Equal(new string('A', 64), result.Sha256); Assert.True(result.HasBiosBoot); Assert.True(result.HasUefiBoot);
            Assert.Contains(runner.Arguments!, x => x.StartsWith("-bootdata:2", StringComparison.Ordinal)); Assert.Empty(Directory.EnumerateFiles(root, "*.temporaria.iso", SearchOption.TopDirectoryOnly));
            await Assert.ThrowsAsync<IOException>(() => new IsoBuildService(runner, new Inspector(), fakeOscdimg, workspaceRoot).BuildAsync(media.MediaRoot, output));
            var rejectedOutput = Path.Combine(root, "saida-reprovada.iso");
            await Assert.ThrowsAsync<InvalidDataException>(() => new IsoBuildService(runner, new RejectingInspector(), fakeOscdimg, workspaceRoot).BuildAsync(media.MediaRoot, rejectedOutput));
            Assert.False(File.Exists(rejectedOutput)); Assert.Empty(Directory.EnumerateFiles(root, "*.temporaria.iso", SearchOption.TopDirectoryOnly));
        }
        finally { Directory.Delete(root, true); }
    }
}


