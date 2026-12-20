using System.Text.Json;
using Xunit;
using YnixOS.Core;
using YnixOS.Engine;

namespace YnixOS.Tests;
public class ProfileValidationTests
{
    [Fact] public void AcceptsSafeProfile() { var p = new CustomizationProfile("clean-everyday", "Clean Everyday", 1, "Base profile", "SAFE", [], [], ["Windows Update"]); Assert.Empty(ProfileValidator.Validate(p)); }
    [Fact] public void RejectsProtectedComponentRemoval() { var p = new CustomizationProfile("bad", "Bad", 1, "", "SAFE", ["Windows Defender"], [], []); Assert.Contains(ProfileValidator.Validate(p), x => x.Code == "profile.protected"); }
    [Fact] public void RejectsUncataloguedApplicationsAndSettings() { var p = new CustomizationProfile("bad", "Bad", 1, "", "SAFE", ["Contoso.App"], ["DisablePrivacy"], []); Assert.Contains(ProfileValidator.Validate(p), x => x.Code == "profile.catalog-unavailable"); Assert.Contains(ProfileValidator.Validate(p), x => x.Code == "profile.settings-unavailable"); }
    [Fact] public void RejectsUnknownRiskAndUnsafeId() { var p = new CustomizationProfile("../bad", "Bad", 0, "", "UNKNOWN", [], [], []); Assert.True(ProfileValidator.Validate(p).Count >= 3); }
    [Fact] public async Task DryRunDoesNotProceedForMissingInputs() { var p = new CustomizationProfile("safe", "Safe", 1, "", "SAFE", [], [], []); Assert.False((await new DryRunService().PlanAsync(p, null, null)).CanProceed); }
    [Fact] public async Task RejectsInvalidProfilePath() { var result = await new ProfileService().LoadAsync("invalid\0path"); Assert.Null(result.Profile); Assert.Contains(result.Issues, x => x.Code == "profile.path"); }
    [Fact] public async Task LoadsAndValidatesProfileFile() { var path = Path.Combine(Path.GetTempPath(), $"ynix-profile-{Guid.NewGuid():N}.json"); try { await File.WriteAllTextAsync(path, """{"id":"unit","name":"Unit","version":1,"description":"test","riskLevel":"SAFE","applications":[],"settings":[],"protectedComponents":[]}"""); var result = await new ProfileService().LoadAsync(path); Assert.NotNull(result.Profile); Assert.Empty(result.Issues); } finally { File.Delete(path); } }
    [Fact] public async Task DryRunReportsIsoAndMissingAdkTool() { var dir = Path.Combine(Path.GetTempPath(), $"ynix-dry-{Guid.NewGuid():N}"); Directory.CreateDirectory(dir); var source = Path.Combine(dir, "source.iso"); try { var bytes = new byte[32775]; bytes[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(bytes, 32769); bytes[32774] = 1; await File.WriteAllBytesAsync(source, bytes); var p = new CustomizationProfile("safe", "Safe", 1, "", "SAFE", [], [], []); var report = await new DryRunService().PlanAsync(p, source, Path.Combine(dir, "output.iso")); Assert.Contains(report.Issues, x => x.Code == "tool.missing.oscdimg"); Assert.False(report.CanProceed); } finally { Directory.Delete(dir, true); } }
}
public class ToolDetectionTests { [Fact] public void ReportsRequiredToolsWithoutThrowing() { var tools = ToolDetector.Detect(); Assert.Contains(tools, x => x.Name == "DISM"); Assert.Contains(tools, x => x.Name == "oscdimg"); } }
public class DismOutputTests
{
    [Fact] public void ParsesImageIndicesAndMetadata() { var result = DismImageInspector.ParseEnglishOutput("Deployment Image Servicing and Management tool\nIndex : 1\nName : Windows 11 Pro\nDescription : Windows 11 Pro\nSize : 15.000.000.000 bytes\nArchitecture : x64\nEdition : Professional\nVersion : 10.0.26100\nIndex : 2\nName : Windows 11 Home\n"); Assert.Equal(2, result.Count); Assert.Equal("Windows 11 Pro", result[0].Name); Assert.Equal(15000000000, result[0].SizeBytes); Assert.Equal("x64", result[0].Architecture); Assert.Equal("Professional", result[0].Edition); Assert.Equal("10.0.26100", result[0].Version); }
    [Fact] public async Task IsoInspectorChecksPvdAtRequiredSectorAndHashes() { var path = Path.Combine(Path.GetTempPath(), $"ynix-{Guid.NewGuid():N}.iso"); try { var data = new byte[32775]; data[32768] = 1; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(data, 32769); data[32774] = 1; await File.WriteAllBytesAsync(path, data); var info = await new ImageInspector().InspectAsync(path); Assert.Empty(info.Issues); Assert.Equal(64, info.Sha256.Length); Assert.False(info.HasInstallImage); } finally { File.Delete(path); } }
}
public class UnattendTests
{
    private static readonly UnattendOptions Valid = new("en-US", "en-US", "0409:00000409", "Pacific Standard Time", "YNIX-LAB", "x64");
    [Fact] public void GeneratesStructurallyValidPasswordFreeAnswerFile() { var service = new UnattendService(); var xml = service.Generate(Valid); var result = service.Validate(xml); Assert.True(result.IsValid); Assert.DoesNotContain("Password", xml, StringComparison.OrdinalIgnoreCase); Assert.Contains("YNIX-LAB", xml); }
    [Fact] public void RejectsInvalidLocaleTimezoneAndName() { var service = new UnattendService(); Assert.Throws<ArgumentException>(() => service.Generate(Valid with { UiLanguage = "not-a-locale", ComputerName = "bad name" })); }
    [Fact] public void RejectsCredentialElementsAndExternalEntities() { var service = new UnattendService(); var unsafeXml = """<!DOCTYPE x [<!ENTITY e SYSTEM "file:///C:/Windows/win.ini">]><unattend xmlns="urn:schemas-microsoft-com:unattend"><Password>&e;</Password></unattend>"""; Assert.False(service.Validate(unsafeXml).IsValid); }
}
public class StructuredLogTests
{
    [Fact] public async Task WritesStructuredJsonAndRotatesWithinRetention() { var dir = Path.Combine(Path.GetTempPath(), $"ynix-logs-{Guid.NewGuid():N}"); try { var logger = new StructuredFileLogger(dir, 1024, 2); var entry = new OperationLogEntry(DateTimeOffset.UtcNow, "build", "test", "operation", 0, 10, "success", null, []); for (var i = 0; i < 40; i++) await logger.WriteAsync(entry); Assert.True(File.Exists(Path.Combine(dir, "operations.jsonl"))); Assert.True(File.Exists(Path.Combine(dir, "operations.1.jsonl"))); Assert.True(File.Exists(Path.Combine(dir, "operations.2.jsonl"))); Assert.False(File.Exists(Path.Combine(dir, "operations.3.jsonl"))); var first = File.ReadLines(Path.Combine(dir, "operations.jsonl")).First(); Assert.Equal("operation", JsonDocument.Parse(first).RootElement.GetProperty("Operation").GetString()); } finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); } }
}


