namespace PrinterShareFixer.Tests;

public sealed class ApplicationEntryPointTests
{
    [Fact]
    public void Classify_NoArguments_StartsGui()
    {
        var decision = ApplicationEntryPoint.Classify([]);

        Assert.Equal(ApplicationLaunchMode.Gui, decision.Mode);
        Assert.Null(decision.UpdateRequest);
    }

    [Theory]
    [InlineData("detect")]
    [InlineData("plan")]
    [InlineData("run")]
    [InlineData("version")]
    [InlineData("update")]
    [InlineData("diag")]
    [InlineData("help")]
    [InlineData("-h")]
    [InlineData("--help")]
    public void Classify_PublicCommand_StartsCli(string command)
    {
        var decision = ApplicationEntryPoint.Classify([command]);

        Assert.Equal(ApplicationLaunchMode.Cli, decision.Mode);
        Assert.Null(decision.UpdateRequest);
    }

    [Fact]
    public void Classify_UnknownArguments_StartsCliForDeterministicError()
    {
        var decision = ApplicationEntryPoint.Classify(["unknown-command"]);

        Assert.Equal(ApplicationLaunchMode.Cli, decision.Mode);
    }

    [Fact]
    public void Classify_ValidInternalUpdateRequest_StartsUpdate()
    {
        var staged = Path.Combine(Path.GetTempPath(), "psf-staged");
        var target = Path.Combine(Path.GetTempPath(), "psf-target");

        var decision = ApplicationEntryPoint.Classify(
        [
            "--apply-update", staged,
            "--target", target,
            "--wait-pid", "1234",
        ]);

        Assert.Equal(ApplicationLaunchMode.Update, decision.Mode);
        Assert.NotNull(decision.UpdateRequest);
        Assert.Equal(staged, decision.UpdateRequest.StagedAppDirectory);
        Assert.Equal(target, decision.UpdateRequest.TargetAppDirectory);
        Assert.Equal(1234, decision.UpdateRequest.WaitProcessId);
    }
}
