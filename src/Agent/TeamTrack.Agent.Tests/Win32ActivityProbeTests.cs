using TeamTrack.Agent.Core.Services;

namespace TeamTrack.Agent.Tests;

public class Win32ActivityProbeTests
{
    [Fact]
    public void GetIdleSeconds_ReturnsNonNegativeValueOnWindows()
    {
        var probe = new Win32ActivityProbe();
        var idle = probe.GetIdleSeconds();
        Assert.True(idle >= 0, $"Expected non-negative idle seconds, got {idle}");
    }

    [Fact]
    public void GetForegroundApplication_DoesNotThrowAndReturnsProcessNameOnly()
    {
        var probe = new Win32ActivityProbe();
        var app = probe.GetForegroundApplication();
        if (app.HasValue)
        {
            Assert.False(string.IsNullOrWhiteSpace(app.Value.ProcessName));
            Assert.False(string.IsNullOrWhiteSpace(app.Value.ExecutableName));
            // Verify no path separators (only filename, never full path or window title)
            Assert.DoesNotContain("\\", app.Value.ExecutableName);
        }
    }
}
