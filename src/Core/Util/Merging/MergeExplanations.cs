using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Builds the plain-language sentences shown next to merge results, e.g. "Mod A sets Damage to 2d6, Mod B to 3d6."
/// </summary>
public static class MergeExplanations
{
	/// <summary>
	/// Values longer than this are left out of sentences; the review grid shows them in full.
	/// </summary>
	public const int MaxQuotedLength = 40;

	private const int MaxListedItems = 3;

	public static string GetModName(MergeRecordLayer layer)
	{
		if (layer == null)
		{
			return "an unknown mod";
		}
		return !String.IsNullOrEmpty(layer.ModName) ? layer.ModName : layer.ModUUID;
	}

	/// <summary>
	/// "A", "A and B", "A, B and C".
	/// </summary>
	public static string JoinNames(IEnumerable<string> names)
	{
		var list = names.ToList();
		if (list.Count == 0)
		{
			return "";
		}
		if (list.Count == 1)
		{
			return list[0];
		}
		return String.Join(", ", list.Take(list.Count - 1)) + " and " + list[list.Count - 1];
	}

	/// <summary>
	/// The names followed by " both" or " all" when there are several, for "Mod A and Mod B both add...".
	/// </summary>
	public static string JoinNamesWithQuantifier(IList<string> names)
	{
		var joined = JoinNames(names);
		if (names.Count == 2)
		{
			return joined + " both";
		}
		if (names.Count > 2)
		{
			return joined + " all";
		}
		return joined;
	}

	/// <summary>
	/// Picks the verb form for one or several subjects: Verb(1, "sets", "set").
	/// </summary>
	public static string Verb(int count, string singular, string plural) => count == 1 ? singular : plural;

	/// <summary>
	/// A value as shown in a sentence: "an empty value" for "", otherwise the value itself.
	/// </summary>
	public static string Show(string value) => value == "" ? "an empty value" : value;

	public static bool IsQuotable(string value) => value == null || value.Length <= MaxQuotedLength;

	/// <summary>
	/// "X, Y and Z", or "X, Y, Z and 4 more".
	/// </summary>
	public static string ListItems(IList<string> items)
	{
		if (items.Count <= MaxListedItems + 1)
		{
			return JoinNames(items);
		}
		return String.Join(", ", items.Take(MaxListedItems)) + $" and {items.Count - MaxListedItems} more";
	}

	public static string DescribeScalarSingleChange(string field, string modName, string baseValue, string value)
	{
		if (value == null)
		{
			return $"Only {modName} changes {field}: it removes it.";
		}
		if (!IsQuotable(value))
		{
			return $"Only {modName} changes {field}.";
		}
		if (baseValue == null)
		{
			return $"Only {modName} changes {field}: it sets it to {Show(value)}.";
		}
		return $"Only {modName} changes {field}, from {Show(baseValue)} to {Show(value)}.";
	}

	public static string DescribeScalarSameChange(string field, IList<string> modNames, string value)
	{
		var subject = JoinNamesWithQuantifier(modNames);
		if (value == null)
		{
			return $"{subject} remove {field}.";
		}
		if (!IsQuotable(value))
		{
			return $"{subject} make the same change to {field}.";
		}
		return $"{subject} set {field} to {Show(value)}.";
	}

	/// <summary>
	/// "Mod A sets Damage to 2d6, Mod B to 3d6." Mods with the same value are grouped.
	/// </summary>
	public static string DescribeScalarClash(string field, IList<KeyValuePair<string, string>> namesAndValues)
	{
		var groups = new List<KeyValuePair<string, List<string>>>();
		foreach (var kvp in namesAndValues)
		{
			var index = groups.FindIndex(x => String.Equals(x.Key, kvp.Value, StringComparison.Ordinal));
			if (index < 0)
			{
				groups.Add(new KeyValuePair<string, List<string>>(kvp.Value, new List<string> { kvp.Key }));
			}
			else
			{
				groups[index].Value.Add(kvp.Key);
			}
		}

		if (groups.Any(x => !IsQuotable(x.Key)))
		{
			var all = groups.SelectMany(x => x.Value).ToList();
			return $"{JoinNames(all)} change {field} in different ways.";
		}

		var parts = new List<string>();
		for (var i = 0; i < groups.Count; i++)
		{
			var names = groups[i].Value;
			var value = groups[i].Key;
			var subject = JoinNames(names);
			if (i == 0)
			{
				parts.Add(value == null
					? $"{subject} {Verb(names.Count, "removes", "remove")} {field}"
					: $"{subject} {Verb(names.Count, "sets", "set")} {field} to {Show(value)}");
			}
			else
			{
				parts.Add(value == null
					? $"{subject} {Verb(names.Count, "removes", "remove")} it"
					: $"{subject} to {Show(value)}");
			}
		}
		return String.Join(", ", parts) + ".";
	}

	public static string DescribeNoChange(string field) => $"No mod changes {field}.";
}
