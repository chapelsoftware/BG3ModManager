using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges a UUID-keyed LSX node (List, ClassDescription, Feat, ActionResourceDefinition): attributes 3-way,
/// list-like attributes as sets, and keyed child nodes (e.g. ClassDescription Tags) as sets by key.
/// </summary>
internal class MergeLsxNodeMerger : MergeRecordMerger
{
	protected override MergeChildPlan AddChildren(MergeRecord baseRecord, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges)
	{
		var hasChildren = (baseRecord != null && baseRecord.Children.Count > 0) || layers.Any(x => x.Record.Children.Count > 0);
		if (!hasChildren)
		{
			return null;
		}
		return MergeChildPlan.Create("", KindRules, baseRecord?.Children, layers, layers.Select(x => x.Record.Children).ToList(), merges);
	}

	public MergeLsxNodeMerger(MergeRules rules, MergeRecordKind kind) : base(rules, kind) { }
}
