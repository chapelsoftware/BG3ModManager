using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The 3-way merge primitives. "Base" is the value before the competing mods; each mod's value is compared with it.
/// A value changed by one mod is taken; the same change made by several is taken; different changes clash.
/// </summary>
public static class MergeThreeWay
{
	/// <summary>
	/// Merges one whole value. Null means the field isn't set (for a mod: the mod removes it).
	/// </summary>
	public static MergeScalarResult MergeScalar(string baseValue, IReadOnlyList<string> modValues)
	{
		var result = new MergeScalarResult { Value = baseValue, Status = MergeStatus.Unchanged };
		for (var i = 0; i < modValues.Count; i++)
		{
			if (!String.Equals(modValues[i], baseValue, StringComparison.Ordinal))
			{
				result.ChangedBy.Add(i);
			}
		}

		if (result.ChangedBy.Count == 0)
		{
			return result;
		}

		var first = modValues[result.ChangedBy[0]];
		var allSame = result.ChangedBy.All(i => String.Equals(modValues[i], first, StringComparison.Ordinal));
		result.Value = modValues[result.LatestChange];
		if (result.ChangedBy.Count == 1)
		{
			result.Status = MergeStatus.Unchanged;
		}
		else
		{
			result.Status = allSame ? MergeStatus.AutoMerged : MergeStatus.NeedsDecision;
		}
		return result;
	}

	/// <summary>
	/// Merges lists of items as sets. Base items are kept unless a mod removes them; items added by any mod are added.
	/// The merged order is base order, then additions in load order.
	/// </summary>
	/// <param name="baseItems">The base items, or null if the base doesn't have the list.</param>
	/// <param name="modItems">Each mod's items, in load order. Null means the mod doesn't have the list, i.e. it has no items.</param>
	/// <param name="getText">The text items are compared by.</param>
	/// <param name="getClashKey">
	/// Optional. Different items with the same non-null key are about the same thing; they clash unless one version has them together.
	/// </param>
	/// <param name="ordered">
	/// False if the order of the items doesn't matter: a version that only reorders them doesn't change the list, and the merged
	/// order is always base order, then additions.
	/// </param>
	public static MergeSetResult<T> MergeSet<T>(IReadOnlyList<T> baseItems, IReadOnlyList<IReadOnlyList<T>> modItems, Func<T, string> getText, Func<T, string> getClashKey = null, bool ordered = true)
	{
		bool same(List<string> a, List<string> b)
		{
			if (ordered)
			{
				return a.SequenceEqual(b, StringComparer.Ordinal);
			}
			return a.Count == b.Count && a.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(b.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal);
		}

		var result = new MergeSetResult<T> { Status = MergeStatus.Unchanged };
		var baseList = baseItems ?? new List<T>();
		var mods = modItems.Select(x => x ?? new List<T>()).ToList();

		var baseTexts = baseList.Select(getText).ToList();
		var baseSet = new HashSet<string>(baseTexts, StringComparer.Ordinal);
		var modTexts = mods.Select(x => x.Select(getText).ToList()).ToList();
		result.ModTexts = modTexts.Select(x => new HashSet<string>(x, StringComparer.Ordinal)).ToList();

		for (var i = 0; i < mods.Count; i++)
		{
			if (!same(modTexts[i], baseTexts))
			{
				result.ChangedBy.Add(i);
			}
		}

		// Base items, kept or removed.
		var seenBase = new HashSet<string>(StringComparer.Ordinal);
		for (var b = 0; b < baseList.Count; b++)
		{
			var text = baseTexts[b];
			var removedBy = new List<int>();
			for (var i = 0; i < mods.Count; i++)
			{
				if (!result.ModTexts[i].Contains(text))
				{
					removedBy.Add(i);
				}
			}

			if (removedBy.Count == 0)
			{
				result.Kept.Add(baseList[b]);
				result.Union.Add(baseList[b]);
				result.UnionTexts.Add(text);
			}
			else if (seenBase.Add(text))
			{
				result.Removed.Add(new MergeSetEntry<T> { Item = baseList[b], Text = text, ModIndexes = removedBy });
			}
		}

		// Additions, in load order.
		var added = new Dictionary<string, MergeSetEntry<T>>(StringComparer.Ordinal);
		for (var i = 0; i < mods.Count; i++)
		{
			for (var k = 0; k < mods[i].Count; k++)
			{
				var text = modTexts[i][k];
				if (baseSet.Contains(text))
				{
					continue;
				}
				if (!added.TryGetValue(text, out var entry))
				{
					entry = new MergeSetEntry<T> { Item = mods[i][k], Text = text };
					added.Add(text, entry);
					result.Added.Add(entry);
					result.Union.Add(mods[i][k]);
					result.UnionTexts.Add(text);
				}
				if (!entry.ModIndexes.Contains(i))
				{
					entry.ModIndexes.Add(i);
				}
			}
		}

		if (getClashKey != null)
		{
			FindClashGroups(result, baseSet, getClashKey);
		}

		if (result.ChangedBy.Count == 0)
		{
			result.Items = baseList.ToList();
			return result;
		}

		var firstTexts = modTexts[result.ChangedBy[0]];
		var allSame = result.ChangedBy.All(i => same(modTexts[i], firstTexts));
		if (allSame)
		{
			// One change, or the same change several times: use it as-is, keeping that mod's order if the order matters.
			result.Status = result.ChangedBy.Count == 1 ? MergeStatus.Unchanged : MergeStatus.AutoMerged;
			result.Items = ordered ? mods[result.ChangedBy[0]].ToList() : result.Union.ToList();
			result.ClashGroups.Clear();
			return result;
		}

		result.Combined = true;
		result.Status = result.ClashGroups.Count > 0 ? MergeStatus.NeedsDecision : MergeStatus.AutoMerged;
		result.Items = ResolveSet(result, -1);
		return result;
	}

	private static void FindClashGroups<T>(MergeSetResult<T> result, HashSet<string> baseSet, Func<T, string> getClashKey)
	{
		var groups = new List<MergeClashGroup<T>>();
		for (var u = 0; u < result.Union.Count; u++)
		{
			var key = getClashKey(result.Union[u]);
			if (key == null)
			{
				continue;
			}
			var group = groups.FirstOrDefault(x => x.Key == key);
			if (group == null)
			{
				group = new MergeClashGroup<T> { Key = key };
				groups.Add(group);
			}
			if (!group.Texts.Contains(result.UnionTexts[u]))
			{
				group.Items.Add(result.Union[u]);
				group.Texts.Add(result.UnionTexts[u]);
			}
		}

		foreach (var group in groups)
		{
			if (group.Texts.Count < 2)
			{
				continue;
			}
			// Items that one version already has together aren't a clash (e.g. a mod deliberately granting two choices from one list).
			var together = group.Texts.All(baseSet.Contains) || result.ModTexts.Any(x => group.Texts.All(x.Contains));
			if (!together)
			{
				result.ClashGroups.Add(group);
			}
		}
	}

	/// <summary>
	/// The merged items with each clash settled: in favour of the preferred mod if it has one of the clashing items,
	/// otherwise of the last mod that has one. Pass -1 to always use the last mod.
	/// </summary>
	public static List<T> ResolveSet<T>(MergeSetResult<T> result, int preferredMod)
	{
		if (result.ClashGroups.Count == 0)
		{
			return result.Union.ToList();
		}

		var dropped = new HashSet<string>(StringComparer.Ordinal);
		foreach (var group in result.ClashGroups)
		{
			var chosen = -1;
			if (preferredMod >= 0 && preferredMod < result.ModTexts.Count && group.Texts.Any(result.ModTexts[preferredMod].Contains))
			{
				chosen = preferredMod;
			}
			else
			{
				for (var i = result.ModTexts.Count - 1; i >= 0; i--)
				{
					if (group.Texts.Any(result.ModTexts[i].Contains))
					{
						chosen = i;
						break;
					}
				}
			}

			foreach (var text in group.Texts)
			{
				if (chosen < 0 || !result.ModTexts[chosen].Contains(text))
				{
					dropped.Add(text);
				}
			}
		}

		var items = new List<T>();
		for (var u = 0; u < result.Union.Count; u++)
		{
			if (!dropped.Contains(result.UnionTexts[u]))
			{
				items.Add(result.Union[u]);
			}
		}
		return items;
	}
}
