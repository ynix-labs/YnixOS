using Xunit;
using YnixOS.Core;
using YnixOS.Engine;

namespace YnixOS.Tests;
public class ProfileValidationTests
{
    [Fact] public void AcceptsSafeProfile() { var p = new CustomizationProfile("clean-everyday", "Clean Everyday", 1, "Base profile", "SAFE", [], [], ["Windows Update"]); Assert.Empty(ProfileValidator.Validate(p)); }
    [Fact] public void RejectsProtectedComponentRemoval() { var p = new CustomizationProfile("bad", "Bad", 1, "", "SAFE", ["Windows Defender"], [], []); Assert.Contains(ProfileValidator.Validate(p), x => x.Code == "profile.protected"); }
    [Fact] public void RejectsUnknownRiskAndUnsafeId() { var p = new CustomizationProfile("../bad", "Bad", 0, "", "UNKNOWN", [], [], []); Assert.True(ProfileValidator.Validate(p).Count >= 3); }
    [Fact] public void DryRunDoesNotProceedForMissingInputs() { var p = new CustomizationProfile("safe", "Safe", 1, "", "SAFE", [], [], []); Assert.False(new DryRunService().Plan(p, null, null).CanProceed); }
}
public class ToolDetectionTests { [Fact] public void ReportsRequiredToolsWithoutThrowing() { var tools = ToolDetector.Detect(); Assert.Contains(tools, x => x.Name == "DISM"); Assert.Contains(tools, x => x.Name == "oscdimg"); } }
