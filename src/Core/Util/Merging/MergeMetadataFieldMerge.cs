using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// A metadata field (MergeKindRules.MetadataFields), e.g. the toolkit version that saved a RootTemplate. It doesn't affect the game,
/// so it never clashes or counts as a change: the merged value is the last competing mod's, or the base's if no mod sets it.
/// It isn't listed in the record's field results.
/// </summary>
internal class MergeMetadataFieldMerge : MergeFieldMerge
{
	public override bool IsMetadata => true;
	public override bool AllowsCustomValue => false;
	public override int LatestChange => -1;

	public override void Choose(int modIndex) { }

	public override void TakeWholeValue(int modIndex) { }

	public MergeMetadataFieldMerge(string name, string baseValue, string baseValueType, List<MergeRecordLayer> layers, List<string> values, List<string> valueTypes) : base(name, layers)
	{
		Result.BaseValue = baseValue;
		for (var i = 0; i < layers.Count; i++)
		{
			Result.ModValues.Add(new KeyValuePair<string, string>(layers[i].ModUUID, values[i]));
		}

		Result.Status = MergeStatus.Unchanged;
		Result.MergedValue = baseValue;
		ValueType = baseValueType ?? "";
		var last = values.FindLastIndex(x => x != null);
		if (last >= 0)
		{
			Result.MergedValue = values[last];
			ValueType = !String.IsNullOrEmpty(valueTypes[last]) ? valueTypes[last] : ValueType;
		}
		Result.Explanation = $"{name} only records how the file was saved, so it isn't merged.";
	}
}
