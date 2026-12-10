using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges a Progression node: scalars 3-way, PassivesAdded/PassivesRemoved/Boosts/Selectors as sets of opaque items
/// (with same-selector clash detection), and SubClasses by Object GUID. Versions that disagree on Level or TableUUID
/// are different nodes reusing a UUID, so the mod loaded last is used as-is.
/// </summary>
internal class MergeProgressionMerger : MergeLsxNodeMerger
{
	protected override string GetRecordLabel(MergeRecord record)
	{
		var name = record.GetValue("Name");
		var level = record.GetValue("Level");
		if (!String.IsNullOrEmpty(name) && !String.IsNullOrEmpty(level))
		{
			return $"{name} level {level}";
		}
		return base.GetRecordLabel(record);
	}

	public MergeProgressionMerger(MergeRules rules) : base(rules, MergeRecordKind.Progression) { }
}
