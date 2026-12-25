using System.Text.RegularExpressions;
using Xunit;

namespace Unvaled.Core.Tests;

/// <summary>ARCHITECTURE §4, invariant 5: only src/Unvaled/Game/ may reach private game members.</summary>
public class ReflectionFenceTests
{
    // HarmonyX helpers, plain System.Reflection lookups and GameAccess's field handles. Patch-target handles
    // (GameAccess.LoadScene and the like, typed MethodInfo) stay allowed: features hand them to Harmony.
    private static readonly Regex Forbidden = new(
        @"\b(AccessTools|Traverse|FieldRefAccess|BindingFlags|GetField|GetFields|GetProperty|GetProperties|GetMethod|GetMethods|"
        + @"FieldInfo|PropertyInfo|PropertySetter|PropertyGetter|GetValue|SetValue)\b|\b(G|GameAccess)\.(Get|Set)\s*[<(]",
        RegexOptions.Compiled);

    [Theory]
    [InlineData("var f = typeof(BaseEnemy).GetField(\"_hitPoints\", BindingFlags.NonPublic);")]
    [InlineData("int hp = G.Get<int>(G.EnemyHitResistCount, e);")]
    [InlineData("GameAccess.Set(GameAccess.EnemyHitResistCount, e, 2);")]
    [InlineData("field.SetValue(e, 3);")]
    [InlineData("AccessTools.Field(typeof(Player), \"_coin\")")]
    public void TheFenceCatchesReflection(string line) => Assert.Matches(Forbidden, line);

    [Theory]
    [InlineData("Pre(GameAccess.LoadScene, nameof(LoadScenePrefix));")]
    [InlineData("void Pre(MethodInfo target, string patch)")]
    [InlineData("Patches info = Harmony.GetPatchInfo(t);")]
    public void TheFenceLetsPatchTargetsThrough(string line) => Assert.DoesNotMatch(Forbidden, line);

    [Fact]
    public void PrivateMemberAccessStaysInsideGameFolder()
    {
        string src = Path.Combine(TestData.RepoRoot, "src");
        string game = Path.Combine(src, "Unvaled", "Game") + Path.DirectorySeparatorChar;
        var files = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                     && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .ToList();
        Assert.Contains(files, f => f.EndsWith("Plugin.cs"));

        var offenders = (from f in files
                         where !f.StartsWith(game, StringComparison.OrdinalIgnoreCase)
                         from line in File.ReadLines(f).Select((text, i) => (text, n: i + 1))
                         where Forbidden.IsMatch(line.text)
                         select $"{Path.GetRelativePath(TestData.RepoRoot, f)}:{line.n}: {line.text.Trim()}").ToList();
        Assert.True(offenders.Count == 0, "Reflection outside Game/:\n" + string.Join("\n", offenders));
    }
}
