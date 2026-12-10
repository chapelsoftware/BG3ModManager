using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges an equipment set: fields (such as the initial weapon set) 3-way, entries of each existing equipment group as a set,
/// and groups new in the mods all added. Groups have no key, so they are matched by position.
/// </summary>
internal class MergeEquipmentMerger : MergeGroupedListMerger
{
	protected override string GroupName => "Equipment group";
	protected override string NewGroupsName => "Added equipment groups";
	protected override string NewGroupsNoun => "equipment groups";
	protected override string EntryNoun => "equipment entries";

	protected override string GetRecordLabel(MergeRecord record) => $"the equipment set {record.Key}";

	public MergeEquipmentMerger(MergeRules rules) : base(rules, MergeRecordKind.Equipment) { }
}
