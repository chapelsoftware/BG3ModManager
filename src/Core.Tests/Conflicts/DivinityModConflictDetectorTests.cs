using DivinityModManager.Models.Conflicts;
using DivinityModManager.Util;

using Xunit;

namespace DivinityModManager.Tests.Conflicts;

public class DivinityModConflictDetectorTests
{
	private static ModConflictModInfo Mod(string name, string[] files, string[] dependencies = null, bool forceLoaded = false)
	{
		return new ModConflictModInfo
		{
			UUID = name + "-uuid",
			Name = name,
			Files = new HashSet<string>(files),
			Dependencies = new HashSet<string>(dependencies ?? Array.Empty<string>()),
			IsForceLoaded = forceLoaded
		};
	}

	[Fact]
	public void NoSharedFiles_NoConflicts()
	{
		var a = Mod("A", new[] { "Public/A/Stats/Generated/Data/A.txt" });
		var b = Mod("B", new[] { "Public/B/Stats/Generated/Data/B.txt" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b });

		Assert.Empty(report.AllEntries);
	}

	[Fact]
	public void SharedFile_LaterModWins()
	{
		var a = Mod("A", new[] { "Public/Shared/Assets/Textures/Icon.dds" });
		var b = Mod("B", new[] { "Public/Shared/Assets/Textures/Icon.dds" });
		var c = Mod("C", new[] { "Public/Shared/Assets/Textures/Icon.dds" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, c, b });

		var entry = Assert.Single(report.Entries);
		Assert.Equal(ModConflictKind.File, entry.Kind);
		Assert.Equal(new[] { a, c, b }, entry.Mods);
		Assert.Same(b, entry.Winner);
		Assert.Equal(new[] { a, c }, entry.Losers);
		Assert.Equal(ModConflictReason.Overlap, entry.Reason);
		Assert.Equal(ModConflictSeverity.Warning, entry.Severity);
	}

	[Fact]
	public void PathsCompareCaseInsensitivelyAndIgnoreSlashStyle()
	{
		var a = Mod("A", new[] { "Public/Shared/Lists/SpellLists.lsx" });
		var b = Mod("B", new[] { "public\\shared\\lists\\spelllists.LSX" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b });

		var entry = Assert.Single(report.Entries);
		Assert.Equal("Public/Shared/Lists/SpellLists.lsx", entry.Key);
	}

	[Fact]
	public void SameFileTwiceInOneMod_IsNotAConflict()
	{
		var a = Mod("A", new[] { "Public/A/File.lsx", "public/a/file.lsx" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a });

		Assert.Empty(report.AllEntries);
	}

	[Fact]
	public void ModListedTwice_CountsOnce()
	{
		var a = Mod("A", new[] { "Public/A/File.lsx" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, a });

		Assert.Empty(report.AllEntries);
	}

	[Fact]
	public void MetaLsx_IsHiddenByDefault()
	{
		var a = Mod("A", new[] { "Mods/Same/meta.lsx" });
		var b = Mod("B", new[] { "Mods/Same/meta.lsx" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b });

		Assert.Empty(report.Entries);
		var hidden = Assert.Single(report.AllEntries);
		Assert.Equal(ModConflictSeverity.Hidden, hidden.Severity);
	}

	[Fact]
	public void MarkdownFiles_AreHiddenByDefault()
	{
		var a = Mod("A", new[] { "Readme.md", "Public/A/Notes.md", "Public/Shared/x.lsx" });
		var b = Mod("B", new[] { "readme.MD", "Public/A/Notes.md", "Public/Shared/x.lsx" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b });

		var entry = Assert.Single(report.Entries);
		Assert.Equal("Public/Shared/x.lsx", entry.Key);
		Assert.Equal(3, report.AllEntries.Count);
	}

	[Fact]
	public void CustomRules_HideMatchingPaths()
	{
		var a = Mod("A", new[] { "Public/Shared/Assets/x.dds", "Public/Shared/Lists/l.lsx" });
		var b = Mod("B", new[] { "Public/Shared/Assets/x.dds", "Public/Shared/Lists/l.lsx" });
		var rules = new ModConflictRules(new[] { "Public/*/Assets/**" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b }, null, rules);

		var entry = Assert.Single(report.Entries);
		Assert.Equal("Public/Shared/Lists/l.lsx", entry.Key);
	}

	[Theory]
	[InlineData("Mods/*/meta.lsx", "Mods/Folder/meta.lsx", true)]
	[InlineData("Mods/*/meta.lsx", "Mods/A/B/meta.lsx", false)]
	[InlineData("Public/**/*.dds", "Public/A/Assets/Textures/x.dds", true)]
	[InlineData("Public/**/*.dds", "Public/A/x.lsx", false)]
	[InlineData("public\\*\\file.txt", "Public/A/FILE.TXT", true)]
	public void IgnoredPathGlobs(string glob, string path, bool expected)
	{
		var rules = new ModConflictRules(new[] { glob });

		Assert.Equal(expected, rules.IsIgnored(ModConflictRules.NormalizePath(path)));
	}

	[Fact]
	public void PatchDependingOnTheModItOverrides_IsInfo()
	{
		var mod = Mod("Mod", new[] { "Public/Mod/Stats/Generated/Data/Spells.txt" });
		var patch = Mod("Patch", new[] { "Public/Mod/Stats/Generated/Data/Spells.txt" }, new[] { mod.UUID });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { mod, patch });

		var entry = Assert.Single(report.Entries);
		Assert.Same(patch, entry.Winner);
		Assert.Equal(ModConflictReason.Patch, entry.Reason);
		Assert.Equal(ModConflictSeverity.Info, entry.Severity);
	}

	[Fact]
	public void PatchDependingThroughAnotherMod_IsInfo()
	{
		var baseMod = Mod("Base", new[] { "Public/Base/File.lsx" });
		var middle = Mod("Middle", new[] { "Public/Middle/Other.lsx" }, new[] { baseMod.UUID });
		var patch = Mod("Patch", new[] { "Public/Base/File.lsx" }, new[] { middle.UUID });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { baseMod, middle, patch });

		Assert.Equal(ModConflictReason.Patch, Assert.Single(report.Entries).Reason);
	}

	[Fact]
	public void DependencyOrderedAfterItsDependent_IsNotAPatch()
	{
		// The game still uses the later mod's copy, which is the dependency's, not the patch's.
		var mod = Mod("Mod", new[] { "Public/Mod/File.lsx" });
		var patch = Mod("Patch", new[] { "Public/Mod/File.lsx" }, new[] { mod.UUID });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { patch, mod });

		var entry = Assert.Single(report.Entries);
		Assert.Same(mod, entry.Winner);
		Assert.Equal(ModConflictReason.Overlap, entry.Reason);
		Assert.Equal(ModConflictSeverity.Warning, entry.Severity);
	}

	[Fact]
	public void PatchMissingOneDependency_IsStillAWarning()
	{
		var a = Mod("A", new[] { "Public/Shared/File.lsx" });
		var b = Mod("B", new[] { "Public/Shared/File.lsx" });
		var patch = Mod("Patch", new[] { "Public/Shared/File.lsx" }, new[] { a.UUID });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b, patch });

		var entry = Assert.Single(report.Entries);
		Assert.Equal(ModConflictReason.Overlap, entry.Reason);
		Assert.Equal(ModConflictSeverity.Warning, entry.Severity);
	}

	[Fact]
	public void DependencyLoop_DoesNotHang()
	{
		var a = Mod("A", new[] { "Public/Shared/File.lsx" }, new[] { "B-uuid" });
		var b = Mod("B", new[] { "Public/Shared/File.lsx" }, new[] { "A-uuid" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b });

		Assert.Equal(ModConflictReason.Patch, Assert.Single(report.Entries).Reason);
	}

	[Fact]
	public void ForceLoadedPak_WinnerIsUndetermined()
	{
		var ordered = Mod("Ordered", new[] { "Public/Gustav/Stats/Generated/Data/Spell_Projectile.txt" });
		var forced = Mod("Forced", new[] { "Public/Gustav/Stats/Generated/Data/Spell_Projectile.txt" }, null, true);

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { ordered }, new[] { forced });

		var entry = Assert.Single(report.Entries);
		Assert.Null(entry.Winner);
		Assert.Empty(entry.Losers);
		Assert.Equal(ModConflictReason.ForceLoaded, entry.Reason);
		Assert.Equal(ModConflictSeverity.Warning, entry.Severity);
		Assert.Equal(new[] { ordered, forced }, entry.Mods);
	}

	[Fact]
	public void ForceLoadedPaks_AreSortedByName()
	{
		var z = Mod("Zeta", new[] { "Public/Gustav/File.lsx" }, null, true);
		var a = Mod("alpha", new[] { "Public/Gustav/File.lsx" }, null, true);

		var report = DivinityModConflictDetector.FindFileConflicts(null, new[] { z, a });

		Assert.Equal(new[] { a, z }, Assert.Single(report.Entries).Mods);
	}

	[Fact]
	public void Report_SortsBySeverityThenPath()
	{
		var mod = Mod("Mod", new[] { "Public/Mod/b.lsx", "Public/Shared/z.lsx" });
		var patch = Mod("Patch", new[] { "Public/Mod/b.lsx" }, new[] { mod.UUID });
		var other = Mod("Other", new[] { "Public/Shared/z.lsx", "Public/Shared/a.lsx" });
		var other2 = Mod("Other2", new[] { "Public/Shared/a.lsx" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { mod, patch, other, other2 });

		Assert.Equal(new[] { "Public/Shared/a.lsx", "Public/Shared/z.lsx", "Public/Mod/b.lsx" }, report.Entries.Select(x => x.Key));
	}

	[Fact]
	public void Summary_SplitsOverridesAndOverriddenBy()
	{
		var a = Mod("A", new[] { "Public/Shared/one.lsx", "Public/Shared/two.lsx" });
		var b = Mod("B", new[] { "Public/Shared/one.lsx" });
		var c = Mod("C", new[] { "Public/Shared/two.lsx" });
		var forced = Mod("Forced", new[] { "Public/Gustav/x.lsx" }, null, true);
		var a2 = Mod("A2", new[] { "Public/Gustav/x.lsx" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { b, a, c, a2 }, new[] { forced });

		var summaryA = report.GetSummaryForMod(a.UUID);
		Assert.Equal(2, summaryA.Entries.Count);
		Assert.Equal("Public/Shared/one.lsx", Assert.Single(summaryA.Overrides).Key);
		Assert.Equal("Public/Shared/two.lsx", Assert.Single(summaryA.OverriddenBy).Key);
		Assert.Empty(summaryA.Undetermined);
		Assert.Equal(ModConflictSeverity.Warning, summaryA.HighestSeverity);

		Assert.Single(report.GetSummaryForMod(a2.UUID).Undetermined);
		Assert.Equal(new[] { b.UUID, a.UUID, c.UUID, a2.UUID, forced.UUID }.OrderBy(x => x), report.ModsWithConflicts.OrderBy(x => x));
	}

	[Fact]
	public void Summary_ForModWithoutConflicts_IsEmpty()
	{
		var report = DivinityModConflictDetector.FindFileConflicts(new[] { Mod("A", new[] { "x" }) });

		var summary = report.GetSummaryForMod("A-uuid");
		Assert.Empty(summary.Entries);
		Assert.Equal(ModConflictSeverity.Hidden, summary.HighestSeverity);
		Assert.Empty(report.GetEntriesForMod(null));
	}
}
