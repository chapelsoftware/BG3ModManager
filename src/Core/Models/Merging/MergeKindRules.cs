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
	/// Attributes that record how the file was saved rather than what the record does, e.g. a RootTemplate's _OriginalFileVersion_
	/// (the toolkit version that saved it). Versions that differ only in these are the same, so a mod that re-saves a record without
	/// changing it doesn't compete. They are never merged or explained: the merged record takes the last competing mod's value.
	/// Only the record's own attributes are checked, not its child nodes'.
	/// </summary>
	public List<string> MetadataFields { get; set; }

	/// <summary>
	/// How child nodes are matched between versions, by node id.
	/// </summary>
	public List<MergeChildKeyRule> ChildKeys { get; set; }

	/// <summary>
	/// Attributes tried, in order, for the key of a child node with no ChildKeys rule. Children with none of them have no key.
	/// </summary>
	public List<string> FallbackChildKeyAttributes { get; set; }

	/// <summary>
	/// Child node ids whose keyed siblings keep their order (e.g. a Race's colours, shown in that order in character creation).
	/// Other keyed children are compared as a set, matched by node id and key. Children with no key always keep their order among
	/// siblings with the same node id; the order between different node ids never matters (LSLib groups children by node id).
	/// </summary>
	public List<string> OrderedChildIds { get; set; }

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

	public bool IsMetadataField(string name) => MetadataFields.Contains(name);

	public bool IsOrderedChild(string nodeId) => OrderedChildIds.Contains(nodeId);

	public override string ToString() => $"[MergeKindRules] Kind({Kind}) ListFields({ListFields.Count}) ChildKeys({ChildKeys.Count})";

	public MergeKindRules()
	{
		ListFields = new List<MergeListFieldRule>();
		IdentityFields = new List<string>();
		CooperativeFields = new List<string>();
		MetadataFields = new List<string>();
		ChildKeys = new List<MergeChildKeyRule>();
		FallbackChildKeyAttributes = new List<string>();
		OrderedChildIds = new List<string>();
		AppendFlagField = "";
		Labels = new List<MergeFieldLabel>();
	}
}
