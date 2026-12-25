using Unvaled.Core;

namespace Unvaled.Core.Tests;

internal static class TestData
{
    public static readonly HashSet<string> PersistentEvents =
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Data", "persistent-events.txt"))
            .Select(l => l.Trim()).Where(l => l.Length > 0).ToHashSet(StringComparer.Ordinal);

    /// <summary>Each arena's own scene bank (bank name = scene name), from banks.txt by tools/gen-persistent-events.ps1.</summary>
    public static readonly ILookup<string, string> ArenaEvents =
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Data", "arena-events.txt"))
            .Select(l => l.Trim().Split(' ')).Where(p => p.Length == 2).ToLookup(p => p[0], p => p[1], StringComparer.Ordinal);

    public static string RepoRoot
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "Unvaled.sln"))) return d.FullName;
            throw new InvalidOperationException("Unvaled.sln not found above " + AppContext.BaseDirectory);
        }
    }

    public static HashSet<EnemyRole> Roles(params EnemyRole[] r) => new(r);

    public static readonly HashSet<EnemyRole> AllRoles = Roles(EnemyRole.Basic, EnemyRole.Veteran, EnemyRole.Ranged, EnemyRole.Champion);

    public static HashSet<string> AllTraits => Traits.All.Select(t => t.Id).ToHashSet();

    public static RunAddress At(int tier, int round, int wave) => new(tier, round, wave, 5, 4);

    /// <summary>A family with its elite folded in (MILESTONE-4: the undead knight is of the undead group).</summary>
    public static string? Group(string? family) => family == null ? null : Bestiary.All.FirstOrDefault(f => f.Elite == family)?.Id ?? family;

    public static EnemyTuning Authored() => new()
    {
        Hp = 25, HitResist = 0, MaxTaunts = 1, RangedBeforeMeleeMin = 0, RangedBeforeMeleeMax = 0,
        BlockChance = 0.3f, CounterChance = 0.2f, TauntChance = 0.1f, ChargeIn = 0.2f, ComboChance = 0.2f,
        ChargeThrow = 0f, CooldownMin = 2f, CooldownMax = 3f, PostBlock = 1f,
    };
}
