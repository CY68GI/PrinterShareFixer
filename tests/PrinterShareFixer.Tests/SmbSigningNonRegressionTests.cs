using PrinterShareFixer.Core.Models;
using PrinterShareFixer.Core.Profiles;
using PrinterShareFixer.Core.Runtime;

namespace PrinterShareFixer.Tests;

public sealed class SmbSigningNonRegressionTests
{
    [Fact]
    public void SmbSigningCompatibilitySwitch_RemainsEnabledByDefaultAndMapsToSmbSigningKey()
    {
        var defaults = new RepairOptions();
        Assert.True(defaults.DisableSmbSigningRequirement);
        Assert.True(defaults.IsStepEnabled("smb-signing"));

        var options = new RepairOptions
        {
            DisableSmbSigningRequirement = false,
            AllowInsecureGuestLogons = true,
            DisablePasswordProtectedSharing = true,
        };

        Assert.False(options.IsStepEnabled("smb-signing"));
        Assert.True(options.IsStepEnabled("insecure-guest"));
        Assert.True(options.IsStepEnabled("passwordless"));
    }

    [Fact]
    public void EveryPrinterSharingProfile_RetainsSmbSigningCompatibilityRepair()
    {
        Assert.Equal(4, RepairProfiles.All.Count);

        foreach (var profile in RepairProfiles.All)
        {
            var step = Assert.Single(profile.Steps, candidate => candidate.Id == "smb.client");
            Assert.Equal("smb-signing", step.OptionKey);
            Assert.Contains("SMB", step.Title, StringComparison.OrdinalIgnoreCase);

            var commands = string.Join('\n', step.Commands);
            Assert.Contains("Set-SmbClientConfiguration -EnableInsecureGuestLogons $true", commands, StringComparison.Ordinal);
            Assert.Contains("Set-SmbClientConfiguration -RequireSecuritySignature $false", commands, StringComparison.Ordinal);
            Assert.Contains("Set-SmbServerConfiguration -RequireSecuritySignature $false", commands, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RegistryBackupAndSnapshotModels_RemainAvailableForBothSmbRoles()
    {
        Assert.Equal(
            @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters",
            RegistryTools.LanmanServer);
        Assert.Equal(
            @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters",
            RegistryTools.LanmanWorkstation);
        Assert.Contains(RegistryTools.LanmanServer, RegistryTools.BackupKeys);
        Assert.Contains(RegistryTools.LanmanWorkstation, RegistryTools.BackupKeys);

        Assert.NotNull(typeof(SystemSnapshot).GetProperty(nameof(SystemSnapshot.ClientRequireSecuritySignature)));
        Assert.NotNull(typeof(SystemSnapshot).GetProperty(nameof(SystemSnapshot.ServerRequireSecuritySignature)));
        Assert.NotNull(typeof(SystemSnapshot).GetProperty(nameof(SystemSnapshot.ServerRequireSecuritySignatureReg)));
        Assert.NotNull(typeof(SystemSnapshot).GetProperty(nameof(SystemSnapshot.WorkstationRequireSecuritySignatureReg)));
    }

    [Fact]
    public void UpdateSignatureCleanup_DoesNotRemoveOrRenameSmbSigningSurface()
    {
        var root = FindRepositoryRoot();

        AssertSourceRetains(
            root,
            Path.Combine("src", "PrinterShareFixer", "Core", "Models", "RepairOptions.cs"),
            "DisableSmbSigningRequirement",
            "\"smb-signing\" => DisableSmbSigningRequirement");

        AssertSourceRetains(
            root,
            Path.Combine("src", "PrinterShareFixer", "Core", "Profiles", "CommonSteps.cs"),
            "public static RepairStep SmbCompatibility()",
            "Id = \"smb.client\"",
            "OptionKey = \"smb-signing\"",
            "Set-SmbClientConfiguration -RequireSecuritySignature $false",
            "Set-SmbServerConfiguration -RequireSecuritySignature $false",
            "RegistryTools.LanmanServer",
            "RegistryTools.LanmanWorkstation",
            "RegistryTools.LanmanServer, \"RequireSecuritySignature\", 0",
            "RegistryTools.LanmanWorkstation, \"RequireSecuritySignature\", 0");

        AssertSourceRetains(
            root,
            Path.Combine("src", "PrinterShareFixer", "Core", "Runtime", "RegistryTools.cs"),
            "public const string LanmanServer",
            "public const string LanmanWorkstation",
            "LanmanServer,",
            "LanmanWorkstation,");

        AssertSourceRetains(
            root,
            Path.Combine("src", "PrinterShareFixer", "Core", "Runtime", "SystemSnapshot.cs"),
            "ClientRequireSecuritySignature",
            "ServerRequireSecuritySignature",
            "Get-SmbClientConfiguration",
            "Get-SmbServerConfiguration",
            "$client.RequireSecuritySignature",
            "$server.RequireSecuritySignature");

        AssertSourceRetains(
            root,
            Path.Combine("src", "PrinterShareFixer", "Core", "Diagnostics", "DiagnosticReport.cs"),
            "4. SMB 客户端配置",
            "5. SMB 服务端配置",
            "Get-SmbClientConfiguration",
            "Get-SmbServerConfiguration",
            "RequireSecuritySignature");

        AssertSourceRetains(
            root,
            Path.Combine("src", "PrinterShareFixer", "UI", "Pages", "RepairPage.xaml"),
            "x:Name=\"SigningCheckBox\"",
            "取消 SMB 签名强制");

        AssertSourceRetains(
            root,
            Path.Combine("src", "PrinterShareFixer", "UI", "Pages", "RepairPage.xaml.cs"),
            "DisableSmbSigningRequirement = SigningCheckBox.IsChecked");

        AssertSourceRetains(
            root,
            Path.Combine("src", "PrinterShareFixer", "Cli", "Program.cs"),
            "signing=true|false",
            "\"signing\"",
            "options.DisableSmbSigningRequirement = value");
    }

    private static void AssertSourceRetains(string root, string relativePath, params string[] requiredText)
    {
        var path = Path.Combine(root, relativePath);
        Assert.True(File.Exists(path), $"Required SMB-signing source file is missing: {relativePath}");

        var source = File.ReadAllText(path);
        foreach (var text in requiredText)
        {
            Assert.True(
                source.Contains(text, StringComparison.Ordinal),
                $"SMB-signing repository invariant was removed or renamed in {relativePath}: {text}");
        }
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PrinterShareFixer.sln")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Unable to locate the repository root.");
    }
}
