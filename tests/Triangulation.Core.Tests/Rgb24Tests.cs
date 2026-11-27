using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class Rgb24Tests
{
    [Fact]
    public void Luminance_MatchesLegacyWeights()
    {
        Assert.Equal(255, Rgb24.White.Luminance);
        Assert.Equal(0, Rgb24.Black.Luminance);
        Assert.Equal(76, new Rgb24(255, 0, 0).Luminance);
        Assert.Equal(150, new Rgb24(0, 255, 0).Luminance);
        Assert.Equal(28, new Rgb24(0, 0, 255).Luminance);
    }

    [Fact]
    public void Luminance_UsesIntegerDivisionLikeLegacyCode()
    {
        // (30 * 100 + 59 * 99) / 100 = 88.41 -> 88
        Assert.Equal(88, new Rgb24(100, 99, 0).Luminance);
        // (11 * 100 + 30 * 100 + 59 * 100) / 100 = 100
        Assert.Equal(100, new Rgb24(100, 100, 100).Luminance);
    }

    [Fact]
    public void RecordEquality_ComparesChannels()
    {
        Assert.Equal(new Rgb24(1, 2, 3), new Rgb24(1, 2, 3));
        Assert.NotEqual(new Rgb24(1, 2, 3), new Rgb24(3, 2, 1));
    }
}
