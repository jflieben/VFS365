using System.Diagnostics;
using Vfs365.Drive.WinFsp;

namespace Vfs365.Tests;

public sealed class WinFspInstallTests
{
    [Fact]
    public void Needed_is_the_version_winfsp_net_checks_for()
    {
        var binding = FileVersionInfo.GetVersionInfo(typeof(Fsp.FileSystemHost).Assembly.Location);
        Assert.Equal(new Version(binding.FileMajorPart, binding.FileMinorPart), WinFspInstall.Needed);
    }

    [Theory]
    [InlineData("2.2.26323.b0508fa", "2.2.26323")]
    [InlineData("2.1.25156.ddca7bd", "2.1.25156")]
    [InlineData("2.2", "2.2")]
    [InlineData("2", null)]
    [InlineData("unknown version", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void A_file_version_reads_as_its_numeric_start(string? fileVersion, string? expected) =>
        Assert.Equal(expected is null ? null : Version.Parse(expected), WinFspInstall.Parse(fileVersion));

    [Fact]
    public void The_same_major_version_from_the_needed_minor_on_is_supported()
    {
        Assert.True(WinFspInstall.Supported(new Version(2, 2, 26323)));
        Assert.True(WinFspInstall.Supported(new Version(2, 3)));
        Assert.False(WinFspInstall.Supported(new Version(2, 1, 25156)));
        Assert.False(WinFspInstall.Supported(new Version(3, 0)));
        Assert.False(WinFspInstall.Supported(new Version(1, 9)));
    }
}
