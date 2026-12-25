using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class PoolBudgetTests
{
    [Theory]
    [InlineData(40, 4, 4)]
    [InlineData(14, 4, 4)]
    [InlineData(13, 4, 3)]
    [InlineData(10, 4, 3)]
    [InlineData(9, 4, 2)]
    [InlineData(6, 4, 2)]
    [InlineData(5, 4, 1)]
    [InlineData(0, 4, 1)]
    [InlineData(14, 2, 2)]
    [InlineData(0, 2, 1)]
    public void AliveCap(int free, int max, int expected) => Assert.Equal(expected, PoolBudget.AliveCap(free, max));

    [Theory]
    [InlineData(10, 8, 2, true)]
    [InlineData(10, 8, 3, false)]
    [InlineData(7, 8, 0, false)]
    public void CanSpawn(int free, int minFree, int extra, bool expected) => Assert.Equal(expected, PoolBudget.CanSpawn(free, minFree, extra));
}
