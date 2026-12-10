using DivinityModManager.Models.Conflicts;

using System.Text;

namespace DivinityModManager.Util;

/// <summary>
/// Builds the text shown for mod file conflicts in tooltips, the conflicts window, and the copied report.
/// </summary>
public static class DivinityModConflictFormatter
{
	/// <summary>
	/// The most mods listed under each tooltip heading, before the rest are summarized as "...and N more".
	/// </summary>
	public const int MAX_TOOLTIP_MODS = 10;

	public const string UNDETERMINED_WINNER_TEXT = "Undetermined (force-loaded)";

	private class OtherModCount
	{
		public string Name { get; set; }
		public int Files { get; set; }
		public bool AllPatches { get; set; }
	}

	/// <summary>
	/// Text for the mod's tooltip, listing the other mods it overrides, is overridden by, or competes with, and how many files each.
	/// Empty if the mod has no visible conflicts.
	/// </summary>
	public static string GetToolTipText(ModConflictSummary summary, int maxModsPerSection = MAX_TOOLTIP_MODS)
	{
		if (summary == null || summary.Entries.Count == 0)
		{
			return "";
		}

		var sb = new StringBuilder();
		AppendSection(sb, "Overrides:", summary.Overrides.Select(x => (x, x.Mods.Where(m => m.UUID != summary.UUID))), maxModsPerSection);
		AppendSection(sb, "Overridden by:", summary.OverriddenBy.Select(x => (x, Enumerable.Repeat(x.Winner, 1))), maxModsPerSection);
		AppendSection(sb, "Order can't decide (force-loaded):", summary.Undetermined.Select(x => (x, x.Mods.Where(m => m.UUID != summary.UUID))), maxModsPerSection);
		return sb.ToString().TrimEnd();
	}

	private static void AppendSection(StringBuilder sb, string heading, IEnumerable<(ModConflictEntry Entry, IEnumerable<ModConflictModInfo> Mods)> entries, int maxMods)
	{
		var counts = new Dictionary<string, OtherModCount>();
		foreach (var (entry, mods) in entries)
		{
			foreach (var mod in mods)
			{
				if (!counts.TryGetValue(mod.UUID, out var count))
				{
					count = new OtherModCount { Name = mod.Name, AllPatches = true };
					counts.Add(mod.UUID, count);
				}
				count.Files++;
				count.AllPatches &= entry.Reason == ModConflictReason.Patch;
			}
		}

		if (counts.Count == 0)
		{
			return;
		}

		sb.AppendLine(heading);
		var sorted = counts.Values.OrderByDescending(x => x.Files).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
		foreach (var count in sorted.Take(maxMods))
		{
			var files = count.Files == 1 ? "1 file" : $"{count.Files} files";
			var patch = count.AllPatches ? ", patch" : "";
			sb.AppendLine($"{count.Name} ({files}{patch})");
		}
		if (sorted.Count > maxMods)
		{
			sb.AppendLine($"...and {sorted.Count - maxMods} more");
		}
	}

	/// <summary>
	/// The name of the mod whose file the game uses.
	/// </summary>
	public static string GetWinnerText(ModConflictEntry entry)
	{
		return entry.Winner != null ? entry.Winner.Name : UNDETERMINED_WINNER_TEXT;
	}

	/// <summary>
	/// The names of the other mods involved, in load order.
	/// </summary>
	public static string GetOtherModsText(ModConflictEntry entry)
	{
		return String.Join(", ", entry.Mods.Where(x => x != entry.Winner).Select(x => x.Name));
	}

	/// <summary>
	/// A plain text report of the given conflicts, for copying to the clipboard.
	/// </summary>
	public static string GetReportText(IEnumerable<ModConflictEntry> entries)
	{
		var list = entries.ToList();
		var sb = new StringBuilder();

		var counts = list.GroupBy(x => x.Severity).OrderByDescending(x => x.Key).Select(x => $"{x.Count()} {x.Key}");
		sb.AppendLine($"Mod file conflicts: {list.Count}");
		if (list.Count > 0)
		{
			sb.AppendLine($"({String.Join(", ", counts)})");
		}

		foreach (var entry in list)
		{
			sb.AppendLine();
			sb.AppendLine($"[{entry.Severity}] {entry.Key}");
			sb.AppendLine($"Winner: {GetWinnerText(entry)}");
			sb.AppendLine($"Mods (load order): {String.Join(", ", entry.Mods.Select(x => x.Name))}");
			if (entry.Reason == ModConflictReason.Patch)
			{
				sb.AppendLine("The winner depends on the other mods, so this is probably intended.");
			}
		}
		return sb.ToString();
	}
}
