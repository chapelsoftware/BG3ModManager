using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges a treasure table. A version with CanMerge 1 is added to the earlier table by the game rather than replacing it,
/// so if every competing version has it there is nothing to merge. Otherwise the merged table is written in full (without CanMerge):
/// object lines of each existing subtable are merged as a set, with lines for the same item but different chances or counts clashing,
/// and subtables new in the mods are all added.
/// </summary>
internal class MergeTreasureTableMerger : MergeGroupedListMerger
{
	protected override string GroupName => "Subtable";
	protected override string NewGroupsName => "Added subtables";
	protected override string NewGroupsNoun => "loot";
	protected override string EntryNoun => "loot entries";

	private bool IsAppending(MergeRecord record) => !String.IsNullOrEmpty(KindRules.AppendFlagField) && record.GetValue(KindRules.AppendFlagField) == "1";

	protected override List<MergeChildNode> GetEffectiveGroups(MergeRecord baseRecord, MergeRecordLayer layer)
	{
		if (IsAppending(layer.Record) && baseRecord != null)
		{
			return baseRecord.Children.Concat(layer.Record.Children).ToList();
		}
		return layer.Record.Children;
	}

	/// <summary>
	/// The item an object line drops: its key, else the first value up to the first comma, without quotes.
	/// </summary>
	protected override string GetEntryClashKey(MergeChildNode entry)
	{
		if (!String.IsNullOrEmpty(entry.Key))
		{
			return $"{entry.Id}|{entry.Key}";
		}
		var value = entry.Fields.FirstOrDefault()?.Value;
		if (String.IsNullOrEmpty(value))
		{
			return null;
		}
		var comma = value.IndexOf(',');
		var item = (comma >= 0 ? value.Substring(0, comma) : value).Replace("\"", "").Trim();
		return item != "" ? $"{entry.Id}|{item}" : null;
	}

	protected override void AddFields(MergeRecord baseRecord, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges)
	{
		base.AddFields(baseRecord, layers, merges);
		var flag = merges.FirstOrDefault(x => x.Result.Name == KindRules.AppendFlagField);
		if (flag != null)
		{
			flag.Result.Status = MergeStatus.Unchanged;
			flag.Result.MergedValue = null;
			flag.Result.ChosenModUUID = "";
			flag.Result.Explanation = $"The merged table lists everything, so it's written without {flag.Result.Name}.";
		}
	}

	protected override string FindCooperativeReason(MergeRecord baseRecord, List<MergeRecordLayer> layers)
	{
		if (layers.All(x => IsAppending(x.Record)))
		{
			var names = layers.Select(MergeExplanations.GetModName).ToList();
			return $"{MergeExplanations.JoinNamesWithQuantifier(names)} add to {GetRecordLabel(layers[layers.Count - 1].Record)} with {KindRules.AppendFlagField} 1, "
				+ "so the game combines their loot itself. Nothing needs merging.";
		}
		return null;
	}

	protected override string GetRecordLabel(MergeRecord record) => $"the treasure table {record.Key}";

	public MergeTreasureTableMerger(MergeRules rules) : base(rules, MergeRecordKind.TreasureTable) { }
}
