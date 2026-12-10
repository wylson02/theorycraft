namespace Theorycraft.Ingestion.Tests;

/// <summary>Threshold: strictly more than 10% of the previous count (16.24.1 shop: 211 items).</summary>
public class ShopItemCountCheckTests
{
    [Theory]
    [InlineData(211, 211, false)]
    [InlineData(211, 232, false)]   // +21 = +9.95%
    [InlineData(211, 233, true)]    // +22 = +10.43%
    [InlineData(211, 190, false)]   // -21 = -9.95%
    [InlineData(211, 189, true)]    // -22 = -10.43%
    [InlineData(200, 220, false)]   // exactly +10%: not reported
    [InlineData(200, 221, true)]    // +10.5%
    [InlineData(200, 180, false)]   // exactly -10%
    [InlineData(0, 0, false)]
    [InlineData(0, 5, true)]        // empty previous shop: any item is suspicious
    [InlineData(211, 0, true)]      // filter rejects everything
    public void IsSuspicious_KnownValues(int previous, int current, bool expected)
    {
        Assert.Equal(expected, ShopItemCountCheck.IsSuspicious(previous, current));
    }

    [Fact]
    public void IsSuspicious_NegativeCount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ShopItemCountCheck.IsSuspicious(-1, 10));
    }
}
