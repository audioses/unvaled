using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class SpawnRingTests
{
    private static float Gap(float a, float b)
    {
        float d = Math.Abs(a - b) % 360f;
        return Math.Min(d, 360f - d);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BearingsAreInsideTheArcAndSeparated(bool surrounded)
    {
        for (ulong seed = 1; seed <= 500; seed++)
        for (int n = 0; n <= SpawnRing.MaxCount; n++)
        {
            var b = SpawnRing.Bearings(n, surrounded, new Rng(seed));
            Assert.Equal(n, b.Length);
            Assert.All(b, x => Assert.True(Math.Abs(x) < SpawnRing.MaxAbsBearingDeg));
            for (int i = 0; i < b.Length; i++)
            for (int j = i + 1; j < b.Length; j++)
                Assert.True(Gap(b[i], b[j]) >= SpawnRing.MinSeparationDeg, $"{b[i]} vs {b[j]}");
            Assert.Equal(b.OrderBy(x => x), b);   // left to right
        }
    }

    [Fact]
    public void SurroundedWidensTo130AndNormalNeverDoes()
    {
        var normal = Enumerable.Range(1, 300).SelectMany(s => SpawnRing.Bearings(3, false, new Rng((ulong)s))).ToList();
        var wide = Enumerable.Range(1, 300).SelectMany(s => SpawnRing.Bearings(3, true, new Rng((ulong)s))).ToList();
        Assert.All(normal, x => Assert.True(Math.Abs(x) <= 100f));
        Assert.Contains(wide, x => Math.Abs(x) == SpawnRing.SurroundedDeg);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QueuedSpawnsKeepTheirDistanceFromEnemiesStillWalkingIn(bool surrounded)
    {
        var ring = SpawnRing.Bearings(SpawnRing.MaxCount, surrounded, new Rng(1));
        for (ulong seed = 1; seed <= 300; seed++)
        {
            var rng = new Rng(seed);
            var taken = ring.Where(_ => rng.Next(2) == 0).Take(SpawnRing.MaxCount - 1).ToList();
            float b = SpawnRing.Next(taken, surrounded, rng);
            Assert.Contains(b, ring);
            Assert.All(taken, t => Assert.True(Gap(t, b) >= SpawnRing.MinSeparationDeg, $"{b} next to {t}"));
        }
        Assert.Contains(SpawnRing.Next(null, surrounded, new Rng(3)), ring);
    }

    [Fact]
    public void QueuedSpawnFallsBackToTheFarthestBearingWhenAllAreTaken()
    {
        // None is 40° clear: 0° (10° from the nearest) has the most room, every other bearing is taken outright.
        Assert.Equal(0f, SpawnRing.Next(new[] { -100f, -60f, 60f, 100f, 10f }, false, new Rng(1)));
    }

    [Fact]
    public void TooManyIsRejected()
        => Assert.Throws<ArgumentOutOfRangeException>(() => SpawnRing.Bearings(SpawnRing.MaxCount + 1, false, new Rng(1)));
}
