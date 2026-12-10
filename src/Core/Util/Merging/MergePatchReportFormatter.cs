using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Plain-language text for merge results: record and field labels, status labels, and the copyable report.
/// </summary>
public static class MergePatchReportFormatter
{
	private static readonly Dictionary<string, string> _statsTypeNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		{ "SpellData", "Spell" },
		{ "PassiveData", "Passive" },
		{ "StatusData", "Status" },
		{ "InterruptData", "Interrupt" },
		{ "CriticalHitTypeData", "Critical Hit Type" },
		{ "Weapon", "Weapon" },
		{ "Armor", "Armor" },
		{ "Object", "Item" },
		{ "Character", "Character" },
	};

	public static string GetKindLabel(MergeRecordKind kind)
	{
		return kind switch
		{
			MergeRecordKind.StatsEntry => "Stats",
			MergeRecordKind.List => "Lists",
			MergeRecordKind.Progression => "Progressions",
			MergeRecordKind.ClassDescription => "Class Descriptions",
			MergeRecordKind.Feat => "Feats",
			MergeRecordKind.ActionResource => "Action Resources",
			MergeRecordKind.LocaHandle => "Localization",
			MergeRecordKind.RootTemplate => "Root Templates",
			MergeRecordKind.Race => "Races",
			MergeRecordKind.TreasureTable => "Treasure Tables",
			MergeRecordKind.Equipment => "Equipment",
			MergeRecordKind.ItemCombo => "Item Combinations",
			_ => kind.ToString()
		};
	}

	/// <summary>
	/// The singular name of a record of the given kind and type, e.g. "Spell" for a SpellData stats entry.
	/// </summary>
	public static string GetRecordTypeLabel(MergeRecordKind kind, string type)
	{
		return kind switch
		{
			MergeRecordKind.StatsEntry => !String.IsNullOrEmpty(type) && _statsTypeNames.TryGetValue(type, out var name) ? name : (String.IsNullOrEmpty(type) ? "Stats entry" : SplitWords(type)),
			MergeRecordKind.List => !String.IsNullOrEmpty(type) ? SplitWords(type) : "List",
			MergeRecordKind.Progression => "Progression",
			MergeRecordKind.ClassDescription => "Class",
			MergeRecordKind.Feat => "Feat",
			MergeRecordKind.ActionResource => "Action resource",
			MergeRecordKind.LocaHandle => "Text",
			MergeRecordKind.RootTemplate => "Template",
			MergeRecordKind.Race => "Race",
			MergeRecordKind.TreasureTable => "Treasure table",
			MergeRecordKind.Equipment => "Equipment set",
			MergeRecordKind.ItemCombo => "Item combination",
			_ => kind.ToString()
		};
	}

	/// <summary>
	/// Splits a CamelCase identifier into words: "SpellsLearned" becomes "Spells Learned".
	/// </summary>
	public static string SplitWords(string name)
	{
		if (String.IsNullOrEmpty(name))
		{
			return "";
		}
		var sb = new StringBuilder(name.Length + 8);
		for (var i = 0; i < name.Length; i++)
		{
			var c = name[i];
			if (c == '_')
			{
				sb.Append(' ');
				continue;
			}
			if (i > 0 && Char.IsUpper(c))
			{
				var prev = name[i - 1];
				var nextIsLower = i + 1 < name.Length && Char.IsLower(name[i + 1]);
				if (Char.IsLower(prev) || Char.IsDigit(prev) || (Char.IsUpper(prev) && nextIsLower))
				{
					sb.Append(' ');
				}
			}
			sb.Append(c);
		}
		return sb.ToString().Replace("  ", " ").Trim();
	}

	private static MergeRecord GetAnyRecord(MergeRecordResult result)
	{
		return result.Merged ?? result.Base ?? result.Contenders.LastOrDefault()?.Record;
	}

	/// <summary>
	/// A readable title for a record, e.g. Spell "Shout_Rage" or Progression "Barbarian" level 3.
	/// </summary>
	public static string GetRecordTitle(MergeRecordResult result)
	{
		var record = GetAnyRecord(result);
		var typeLabel = GetRecordTypeLabel(result.Kind, record?.Type);
		var name = record?.GetValue("Name");
		if (result.Kind == MergeRecordKind.StatsEntry || result.Kind == MergeRecordKind.TreasureTable || result.Kind == MergeRecordKind.Equipment
			|| result.Kind == MergeRecordKind.ItemCombo || String.IsNullOrEmpty(name))
		{
			name = result.Key;
		}
		var title = $"{typeLabel} \"{name}\"";
		if (result.Kind == MergeRecordKind.Progression)
		{
			var level = record?.GetValue("Level");
			if (!String.IsNullOrEmpty(level))
			{
				title += $" level {level}";
			}
		}
		return title;
	}

	/// <summary>
	/// The field in plain words, e.g. "Use Costs of Spell "Shout_Rage"".
	/// </summary>
	public static string GetFieldLabel(MergeRecordResult result, MergeFieldResult field)
	{
		return $"{SplitWords(field.Name)} of {GetRecordTitle(result)}";
	}

	/// <summary>
	/// A value for display: "(not set)" for null and "(empty)" for an empty string.
	/// </summary>
	public static string FormatValue(string value)
	{
		if (value == null)
		{
			return "(not set)";
		}
		if (value.Length == 0)
		{
			return "(empty)";
		}
		return value;
	}

	public static string GetStatusSymbol(MergeStatus status)
	{
		return status switch
		{
			MergeStatus.Unchanged => "",
			MergeStatus.AutoMerged => "✔",
			MergeStatus.UserResolved => "✎",
			MergeStatus.DefaultedToLaterMod => "⚑",
			MergeStatus.PickedWinner => "⛔",
			MergeStatus.NeedsDecision => "⚠",
			_ => ""
		};
	}

	public static string GetStatusLabel(MergeStatus status)
	{
		return status switch
		{
			MergeStatus.Unchanged => "Unchanged",
			MergeStatus.AutoMerged => "Merged",
			MergeStatus.UserResolved => "Your choice",
			MergeStatus.DefaultedToLaterMod => "Later mod wins (flagged)",
			MergeStatus.PickedWinner => "Can't merge, one mod wins",
			MergeStatus.NeedsDecision => "Needs a decision",
			_ => status.ToString()
		};
	}

	/// <summary>
	/// The earlier choice and which mods changed the field since, e.g. "Previously chose Mod A; Mod B changed this field."
	/// </summary>
	public static string GetPreviousDecisionText(MergeDecision previous, MergeFieldResult field, Func<string, string> getModName)
	{
		string choice;
		if (String.IsNullOrEmpty(previous.ChosenModUUID))
		{
			choice = $"the custom value \"{FormatValue(previous.CustomValue)}\"";
		}
		else
		{
			choice = getModName(previous.ChosenModUUID);
			if (previous.IsDefaulted)
			{
				choice += " (later mod)";
			}
		}
		var changed = MergeClashResolver.GetChangedModUUIDs(previous, field).Select(getModName).ToList();
		if (changed.Count == 0)
		{
			return $"Previously chose {choice}; the values changed since.";
		}
		return $"Previously chose {choice}; {JoinNames(changed)} changed this field.";
	}

	/// <summary>
	/// "A", "A and B", or "A, B and C".
	/// </summary>
	public static string JoinNames(IReadOnlyList<string> names)
	{
		if (names.Count == 0)
		{
			return "";
		}
		if (names.Count == 1)
		{
			return names[0];
		}
		return String.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
	}

	/// <summary>
	/// Counts of records by status.
	/// </summary>
	public static Dictionary<MergeStatus, int> GetStatusCounts(IEnumerable<MergeRecordResult> results)
	{
		var counts = new Dictionary<MergeStatus, int>();
		foreach (MergeStatus status in Enum.GetValues(typeof(MergeStatus)))
		{
			counts[status] = 0;
		}
		foreach (var result in results)
		{
			counts[result.Status]++;
		}
		return counts;
	}

	/// <summary>
	/// A one-line summary such as "12 merged, 2 your choice, 1 needs a decision".
	/// </summary>
	public static string GetStatusSummary(IEnumerable<MergeRecordResult> results)
	{
		var counts = GetStatusCounts(results);
		var parts = new List<string>();
		foreach (var kvp in counts.Where(x => x.Value > 0 && x.Key != MergeStatus.Unchanged).OrderBy(x => x.Key))
		{
			parts.Add($"{kvp.Value} {GetStatusLabel(kvp.Key).ToLowerInvariant()}");
		}
		return parts.Count > 0 ? String.Join(", ", parts) : "Nothing to merge";
	}

	/// <summary>
	/// The text copied by "Copy Report": a summary, then every record with its fields, values and outcome.
	/// </summary>
	public static string GetReportText(IEnumerable<MergeRecordResult> results, Func<string, string> getModName)
	{
		var list = results.ToList();
		var sb = new StringBuilder();
		sb.Append("Merge patch report: ").Append(list.Count).Append(" record(s); ").Append(GetStatusSummary(list)).Append('\n');
		foreach (var result in list)
		{
			sb.Append('\n');
			sb.Append('[').Append(GetStatusLabel(result.Status)).Append("] ").Append(GetRecordTitle(result)).Append(" (").Append(GetKindLabel(result.Kind)).Append(")\n");
			if (result.Contenders.Count > 0)
			{
				sb.Append("  Mods: ").Append(String.Join(", ", result.Contenders.Select(x => String.IsNullOrEmpty(x.ModName) ? getModName(x.ModUUID) : x.ModName))).Append('\n');
			}
			if (!String.IsNullOrEmpty(result.Explanation))
			{
				sb.Append("  ").Append(result.Explanation).Append('\n');
			}
			foreach (var field in result.Fields.Where(x => x.Status != MergeStatus.Unchanged))
			{
				sb.Append("  ").Append(field.Name).Append(" [").Append(GetStatusLabel(field.Status)).Append("]\n");
				sb.Append("    Base: ").Append(FormatValue(field.BaseValue)).Append('\n');
				foreach (var kvp in field.ModValues)
				{
					sb.Append("    ").Append(getModName(kvp.Key)).Append(": ").Append(FormatValue(kvp.Value)).Append('\n');
				}
				sb.Append("    Result: ").Append(field.Status == MergeStatus.NeedsDecision ? "(undecided)" : FormatValue(field.MergedValue)).Append('\n');
				if (!String.IsNullOrEmpty(field.Explanation))
				{
					sb.Append("    ").Append(field.Explanation).Append('\n');
				}
			}
		}
		return sb.ToString();
	}
}
