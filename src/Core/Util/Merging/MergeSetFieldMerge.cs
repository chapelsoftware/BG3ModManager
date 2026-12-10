using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// A field merged item by item as a set: a ';'-separated list, or a list of child nodes.
/// </summary>
internal abstract class MergeSetFieldMerge<T> : MergeFieldMerge
{
	private readonly string _noun;
	private readonly Func<T, string> _getDisplay;

	protected MergeSetResult<T> Set { get; private set; }
	protected List<List<T>> ModItems { get; private set; }

	/// <summary>
	/// The merged items, in output order.
	/// </summary>
	public List<T> MergedItems { get; protected set; }

	public override int LatestChange => Set.LatestChange;

	public override void Choose(int modIndex)
	{
		if (Set.Combined)
		{
			MergedItems = MergeThreeWay.ResolveSet(Set, modIndex);
			UpdateMergedValue(-1);
		}
		else
		{
			MergedItems = (ModItems[modIndex] ?? new List<T>()).ToList();
			UpdateMergedValue(modIndex);
		}
		Result.ChosenModUUID = Layers[modIndex].ModUUID;
	}

	public override void TakeWholeValue(int modIndex)
	{
		MergedItems = (ModItems[modIndex] ?? new List<T>()).ToList();
		UpdateMergedValue(modIndex);
		Result.ChosenModUUID = Layers[modIndex].ModUUID;
	}

	/// <summary>
	/// Sets Result.MergedValue from MergedItems, or from a mod's own value when sourceIndex isn't -1.
	/// </summary>
	protected abstract void UpdateMergedValue(int sourceIndex);

	protected void Initialize(List<T> baseItems, List<List<T>> modItems, Func<T, string> getText, Func<T, string> getClashKey, bool ordered = true)
	{
		ModItems = modItems;
		Set = MergeThreeWay.MergeSet<T>(baseItems, modItems, getText, getClashKey, ordered);
		Result.Status = Set.Status;
		MergedItems = Set.Items;
		if (Set.ChangedBy.Count == 1)
		{
			Result.ChosenModUUID = Layers[Set.LatestChange].ModUUID;
		}
		BuildItems();
		Result.Explanation = Explain();
	}

	private void BuildItems()
	{
		if (Set.ChangedBy.Count == 0)
		{
			return;
		}
		var keptAdded = new HashSet<string>(StringComparer.Ordinal);
		foreach (var item in Set.Kept)
		{
			var display = _getDisplay(item);
			if (keptAdded.Add(display))
			{
				Result.Items.Add(new MergeListItem { Value = display, State = MergeListItemState.Kept });
			}
		}
		foreach (var entry in Set.Removed)
		{
			Result.Items.Add(new MergeListItem
			{
				Value = _getDisplay(entry.Item),
				State = MergeListItemState.Removed,
				ModUUIDs = entry.ModIndexes.Select(i => Layers[i].ModUUID).ToList()
			});
		}
		foreach (var entry in Set.Added)
		{
			Result.Items.Add(new MergeListItem
			{
				Value = _getDisplay(entry.Item),
				State = MergeListItemState.Added,
				ModUUIDs = entry.ModIndexes.Select(i => Layers[i].ModUUID).ToList()
			});
		}
	}

	private string Explain()
	{
		var name = Result.Name;
		var changed = Set.ChangedBy;
		if (changed.Count == 0)
		{
			return MergeExplanations.DescribeNoChange(name);
		}

		if (changed.Count == 1)
		{
			var mod = changed[0];
			var adds = Set.Added.Where(x => x.ModIndexes.Contains(mod)).Select(x => _getDisplay(x.Item)).ToList();
			var removes = Set.Removed.Where(x => x.ModIndexes.Contains(mod)).Select(x => _getDisplay(x.Item)).ToList();
			var parts = new List<string>();
			if (adds.Count > 0)
			{
				parts.Add($"adds {MergeExplanations.ListItems(adds)}");
			}
			if (removes.Count > 0)
			{
				parts.Add($"removes {MergeExplanations.ListItems(removes)}");
			}
			if (parts.Count == 0)
			{
				return $"Only {GetModName(mod)} changes {name}: it reorders the {_noun}.";
			}
			return $"Only {GetModName(mod)} changes {name}: it {String.Join(" and ", parts)}.";
		}

		if (!Set.Combined)
		{
			return $"{MergeExplanations.JoinNamesWithQuantifier(GetModNames(changed))} make the same change to {name}.";
		}

		var sentences = new List<string>();
		var clashTexts = new HashSet<string>(Set.ClashGroups.SelectMany(x => x.Texts), StringComparer.Ordinal);
		if (Set.ClashGroups.Count > 0)
		{
			var details = new List<string>();
			foreach (var group in Set.ClashGroups)
			{
				for (var t = 0; t < group.Texts.Count; t++)
				{
					var holders = changed.Where(i => Set.ModTexts[i].Contains(group.Texts[t])).ToList();
					if (holders.Count == 0)
					{
						continue;
					}
					details.Add($"{MergeExplanations.JoinNames(GetModNames(holders))} {MergeExplanations.Verb(holders.Count, "has", "have")} {_getDisplay(group.Items[t])}");
				}
			}
			var involved = changed.Where(i => clashTexts.Any(Set.ModTexts[i].Contains)).ToList();
			sentences.Add($"{MergeExplanations.JoinNames(GetModNames(involved))} change the same {_noun} in different ways: {String.Join(", ", details)}.");
		}

		var adders = Set.Added.Where(x => !clashTexts.Contains(x.Text)).SelectMany(x => x.ModIndexes).Distinct().OrderBy(x => x).ToList();
		if (adders.Count >= 2)
		{
			var keeps = Set.ClashGroups.Count > 0 ? "their other additions are all kept" : "the merged list keeps all of them";
			sentences.Add($"{MergeExplanations.JoinNamesWithQuantifier(GetModNames(adders))} add {_noun}; {keeps}.");
		}
		else if (adders.Count == 1)
		{
			var adds = Set.Added.Where(x => !clashTexts.Contains(x.Text) && x.ModIndexes.Contains(adders[0])).Select(x => _getDisplay(x.Item)).ToList();
			sentences.Add($"{GetModName(adders[0])} adds {MergeExplanations.ListItems(adds)}.");
		}

		var removers = Set.Removed.SelectMany(x => x.ModIndexes).Distinct().OrderBy(x => x).ToList();
		foreach (var remover in removers)
		{
			var removes = Set.Removed.Where(x => x.ModIndexes.Contains(remover)).Select(x => _getDisplay(x.Item)).ToList();
			sentences.Add($"{GetModName(remover)} removes {MergeExplanations.ListItems(removes)}, so the merged list doesn't have {(removes.Count == 1 ? "it" : "them")}.");
		}

		if (sentences.Count == 0)
		{
			sentences.Add($"{MergeExplanations.JoinNames(GetModNames(changed))} change {name}; the changes are combined.");
		}
		return String.Join(" ", sentences);
	}

	protected MergeSetFieldMerge(string name, string noun, List<MergeRecordLayer> layers, Func<T, string> getDisplay) : base(name, layers)
	{
		_noun = !String.IsNullOrEmpty(noun) ? noun : "items";
		_getDisplay = getDisplay;
	}
}
