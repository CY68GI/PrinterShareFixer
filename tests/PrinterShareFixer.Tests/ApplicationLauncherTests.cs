namespace PrinterShareFixer.Tests;

public sealed class ApplicationLauncherTests
{
    [Fact]
    public void Run_CliMode_DoesNotInvokeGuiOrUpdate()
    {
        var cliCalled = false;
        var guiCalled = false;
        var updateCalled = false;

        var exitCode = ApplicationLauncher.Run(
            ["help"],
            _ => { updateCalled = true; return 10; },
            _ => { cliCalled = true; return 7; },
            () => { guiCalled = true; return 9; });

        Assert.Equal(7, exitCode);
        Assert.True(cliCalled);
        Assert.False(guiCalled);
        Assert.False(updateCalled);
    }

    [Fact]
    public void Run_NoArguments_InvokesOnlyGui()
    {
        var cliCalled = false;
        var guiCalled = false;

        var exitCode = ApplicationLauncher.Run(
            [],
            _ => 10,
            _ => { cliCalled = true; return 7; },
            () => { guiCalled = true; return 9; });

        Assert.Equal(9, exitCode);
        Assert.True(guiCalled);
        Assert.False(cliCalled);
    }

    [Fact]
    public void Run_UpdateMode_DoesNotInvokeGuiOrCli()
    {
        var cliCalled = false;
        var guiCalled = false;
        var updateCalled = false;
        var staged = Path.Combine(Path.GetTempPath(), "psf-launcher-staged");
        var target = Path.Combine(Path.GetTempPath(), "psf-launcher-target");

        var exitCode = ApplicationLauncher.Run(
            ["--apply-update", staged, "--target", target],
            _ => { updateCalled = true; return 3; },
            _ => { cliCalled = true; return 7; },
            () => { guiCalled = true; return 9; });

        Assert.Equal(3, exitCode);
        Assert.True(updateCalled);
        Assert.False(cliCalled);
        Assert.False(guiCalled);
    }
}
