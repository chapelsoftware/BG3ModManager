namespace DivinityModManager.Models.Merging;

/// <summary>
/// The merge rules for one kind of record. Fields not listed in ListFields are compared as whole values.
/// </summary>
public class MergeKindRules
{
	public MergeRecordKind Kind { get; set; }

	/// <summary>
	/// Fields holding ';'-separated items that are merged as sets: base items are kept unless a mod removes them, and additions are combined.
	/// </summary>
	public List<MergeListFieldRule> ListFields { get; set; }

	/// <summary>
	/// Fields that identify what the record is (e.g. a Progression's Level and TableUUID).
	/// If the versions disagree on one, they are really different records reusing a key, so the mod loaded last is used as-is.
	/// </summary>
	public List<string> IdentityFields { get; set; }

	/// <summary>
	/// A mod version that sets one of these fields is additive on its own (e.g. a list with MergedInto), so it doesn't compete.
	/// </summary>
	public List<string> CooperativeFields { get; set; }

	/// <summary>
	/// How child nodes are matched between versions, by node id.
	/// </summary>
	public List<MergeChildKeyRule> ChildKeys { get; set; }

	/// <summary>
	/// Attributes tried, in order, for the key of a child node with no ChildKeys rule. Children with none of them have no key.
	/// </summary>
	public List<string> FallbackChildKeyAttributes { get; set; }

	/// <summary>
	/// A field that, set to "1", makes the game add the record to the earlier definition instead of replacing it (TreasureTable CanMerge).
	/// Empty if the kind has none.
	/// </summary>
	public string AppendFlagField { get; set; }

	/// <summary>
	/// Plain-language names for fields and child nodes, shown in explanations, e.g. VisualTemplate is "appearance".
	/// </summary>
	public List<MergeFieldLabel> Labels { get; set; }

	public MergeListFieldRule GetListField(string fieldName) => ListFields.FirstOrDefault(x => x.Name == fieldName);

	public MergeChildKeyRule GetChildKey(string nodeId) => ChildKeys.FirstOrDefault(x => x.NodeId == nodeId);

	public string GetLabel(string name) => Labels.FirstOrDefault(x => x.Name == name)?.Label;

	public override string ToString() => $"[MergeKindRules] Kind({Kind}) ListFields({ListFields.Count}) ChildKeys({ChildKeys.Count})";

	public MergeKindRules()
	{
		ListFields = new List<MergeListFieldRule>();
		IdentityFields = new List<string>();
		CooperativeFields = new List<string>();
		ChildKeys = new List<MergeChildKeyRule>();
		FallbackChildKeyAttributes = new List<string>();
		AppendFlagField = "";
		Labels = new List<MergeFieldLabel>();
	}
}
