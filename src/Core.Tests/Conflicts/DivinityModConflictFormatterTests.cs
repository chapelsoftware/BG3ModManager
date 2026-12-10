using DivinityModManager.Models.Conflicts;
using DivinityModManager.Util;

using Xunit;

namespace DivinityModManager.Tests.Conflicts;

public class DivinityModConflictFormatterTests
{
	private static ModConflictModInfo Mod(string name, IEnumerable<string> files, string[] dependencies = null, bool forceLoaded = false)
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

	private static string[] Files(params string[] names) => names.Select(x => $"Public/Shared/Assets/{x}.dds").ToArray();

	[Fact]
	public void NoConflicts_EmptyToolTip()
	{
		var a = Mod("A", Files("a"));
		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a });

		Assert.Equal("", DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(a.UUID)));
		Assert.Equal("", DivinityModConflictFormatter.GetToolTipText(null));
	}

	[Fact]
	public void ToolTip_ListsOverridesAndOverriddenByWithFileCounts()
	{
		var a = Mod("A", Files("x", "y"));
		var b = Mod("B", Files("x", "y", "z"));
		var c = Mod("C", Files("z"));

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b, c });

		Assert.Equal("Overrides:\nA (2 files)\nOverridden by:\nC (1 file)",
			DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(b.UUID)).ReplaceLineEndings("\n"));
		Assert.Equal("Overridden by:\nB (2 files)",
			DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(a.UUID)).ReplaceLineEndings("\n"));
		Assert.Equal("Overrides:\nB (1 file)",
			DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(c.UUID)).ReplaceLineEndings("\n"));
	}

	[Fact]
	public void ToolTip_WinnerOfThreeWayConflictOverridesBoth_MiddleModIsOverriddenOnlyByWinner()
	{
		var a = Mod("A", Files("x"));
		var b = Mod("B", Files("x"));
		var c = Mod("C", Files("x"));

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b, c });

		Assert.Equal("Overrides:\nA (1 file)\nB (1 file)",
			DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(c.UUID)).ReplaceLineEndings("\n"));
		Assert.Equal("Overridden by:\nC (1 file)",
			DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(b.UUID)).ReplaceLineEndings("\n"));
	}

	[Fact]
	public void ToolTip_MarksPatches()
	{
		var a = Mod("A", Files("x"));
		var patch = Mod("Patch", Files("x"), new[] { a.UUID });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, patch });

		Assert.Equal("Overrides:\nA (1 file, patch)",
			DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(patch.UUID)).ReplaceLineEndings("\n"));
	}

	[Fact]
	public void ToolTip_ForceLoadedConflictsAreUndetermined()
	{
		var a = Mod("A", Files("x"));
		var forced = Mod("Forced", Files("x"), forceLoaded: true);

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a }, new[] { forced });

		Assert.Equal("Order can't decide (force-loaded):\nForced (1 file)",
			DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(a.UUID)).ReplaceLineEndings("\n"));
		Assert.Equal("Order can't decide (force-loaded):\nA (1 file)",
			DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(forced.UUID)).ReplaceLineEndings("\n"));
	}

	[Fact]
	public void ToolTip_SortsByFileCountAndCapsModsPerSection()
	{
		var winner = Mod("Winner", Files("a", "b", "c", "d"));
		var mods = new List<ModConflictModInfo>
		{
			Mod("M1", Files("a")),
			Mod("M2", Files("a", "b", "c")),
			Mod("M3", Files("a", "b")),
			Mod("M4", Files("d")),
		};
		mods.Add(winner);

		var report = DivinityModConflictDetector.FindFileConflicts(mods);
		var text = DivinityModConflictFormatter.GetToolTipText(report.GetSummaryForMod(winner.UUID), 2);

		Assert.Equal("Overrides:\nM2 (3 files)\nM3 (2 files)\n...and 2 more", text.ReplaceLineEndings("\n"));
	}

	[Fact]
	public void WinnerAndOtherModsText()
	{
		var a = Mod("A", Files("x"));
		var b = Mod("B", Files("x"));
		var c = Mod("C", Files("x"));
		var forced = Mod("Forced", Files("y"), forceLoaded: true);
		var d = Mod("D", Files("y"));

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, c, b, d }, new[] { forced });
		var ordered = report.Entries.Single(x => x.Winner != null);
		var undetermined = report.Entries.Single(x => x.Winner == null);

		Assert.Equal("B", DivinityModConflictFormatter.GetWinnerText(ordered));
		Assert.Equal("A, C", DivinityModConflictFormatter.GetOtherModsText(ordered));
		Assert.Equal(DivinityModConflictFormatter.UNDETERMINED_WINNER_TEXT, DivinityModConflictFormatter.GetWinnerText(undetermined));
		Assert.Equal("D, Forced", DivinityModConflictFormatter.GetOtherModsText(undetermined));
	}

	[Fact]
	public void ReportText_ListsEachConflict()
	{
		var a = Mod("A", new[] { "Public/Shared/Stats/Generated/Data/Spell.txt" });
		var b = Mod("B", new[] { "Public/Shared/Stats/Generated/Data/Spell.txt" }, new[] { a.UUID });
		var c = Mod("C", new[] { "Public/Shared/Lists/SpellLists.lsx" });
		var d = Mod("D", new[] { "Public/Shared/Lists/SpellLists.lsx" });

		var report = DivinityModConflictDetector.FindFileConflicts(new[] { a, b, c, d });
		var text = DivinityModConflictFormatter.GetReportText(report.Entries).ReplaceLineEndings("\n");

		var expected = "Mod file conflicts: 2\n"
			+ "(1 Warning, 1 Info)\n"
			+ "\n"
			+ "[Warning] Public/Shared/Lists/SpellLists.lsx\n"
			+ "Winner: D\n"
			+ "Mods (load order): C, D\n"
			+ "\n"
			+ "[Info] Public/Shared/Stats/Generated/Data/Spell.txt\n"
			+ "Winner: B\n"
			+ "Mods (load order): A, B\n"
			+ "The winner depends on the other mods, so this is probably intended.\n";
		Assert.Equal(expected, text);
	}

	[Fact]
	public void ReportText_NoConflicts()
	{
		Assert.Equal("Mod file conflicts: 0\n", DivinityModConflictFormatter.GetReportText(new List<ModConflictEntry>()).ReplaceLineEndings("\n"));
	}
}
