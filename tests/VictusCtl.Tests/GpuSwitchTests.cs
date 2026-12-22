using VictusCtl.Hardware;

namespace VictusCtl.Tests;

public class GpuSwitchTests
{
    private const string WithApp = """
        +-----------------------------------------------------------------------------------------+
        | Processes:                                                                              |
        |  GPU   GI   CI              PID   Type   Process name                        GPU Memory |
        |        ID   ID                                                               Usage      |
        |=========================================================================================|
        |    0   N/A  N/A           12856    C+G   ...itHub\DFMS\target\olcum\A.exe      N/A      |
        |    0   N/A  N/A            4321    C+G   N/A                                   N/A      |
        |    0   N/A  N/A            999     C+G   C:\Windows\explorer.exe               N/A      |
        +-----------------------------------------------------------------------------------------+
        """;

    private const string NoApps = """
        +-----------------------------------------------------------------------------------------+
        | Processes:                                                                              |
        |  GPU   GI   CI              PID   Type   Process name                        GPU Memory |
        |        ID   ID                                                               Usage      |
        |=========================================================================================|
        |  No running processes found                                                             |
        +-----------------------------------------------------------------------------------------+
        """;

    [Fact] public void ParseProcesses_ReadsTable() =>
        Assert.Equal(new[] { "A.exe", "explorer.exe" }, GpuSwitch.ParseProcesses(WithApp));

    [Fact] public void ParseProcesses_NoProcesses_Empty() => Assert.Empty(GpuSwitch.ParseProcesses(NoApps));

    // 2026-12-22: the card was re-enabled outside the app; "enable" then failed and the app was stuck in Eco.
    [Fact] public void Set_AlreadyInThatState_DoesNotRunPnputil() =>
        GpuSwitch.Set(true, () => true, () => throw new Exception("must not run"), waitMs: 0);

    [Fact] public void Set_ErrorCodeButStateReached_IsSuccess()
    {
        var on = false;
        GpuSwitch.Set(true, () => on, () => { on = true; return (3010, "reboot required"); }, waitMs: 0);
        Assert.True(on);
    }

    [Fact] public void Set_StateNeverReached_ThrowsEvenOnExitCodeZero() =>
        Assert.Throws<InvalidOperationException>(() => GpuSwitch.Set(false, () => true, () => (0, ""), waitMs: 0));

    [Fact] public void Set_WaitsForALateStateChange()
    {
        var reads = 0;
        GpuSwitch.Set(false, () => ++reads < 4, () => (0, ""), waitMs: 0);
        Assert.Equal(4, reads);
    }
}
