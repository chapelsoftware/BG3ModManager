namespace DivinityModManager;

/// <summary>
/// The kinds of game data the merge patch can merge.
/// </summary>
public enum MergeRecordKind
{
	/// <summary>
	/// An entry in a stats .txt file (new entry "Name"), keyed by entry name.
	/// </summary>
	StatsEntry,
	/// <summary>
	/// A SpellList, PassiveList, SkillList, AbilityList or EquipmentList node, keyed by UUID.
	/// </summary>
	List,
	/// <summary>
	/// A Progression node, keyed by UUID.
	/// </summary>
	Progression,
	/// <summary>
	/// A ClassDescription node, keyed by UUID.
	/// </summary>
	ClassDescription,
	/// <summary>
	/// A Feat node, keyed by UUID.
	/// </summary>
	Feat,
	/// <summary>
	/// An ActionResourceDefinition node, keyed by UUID.
	/// </summary>
	ActionResource,
	/// <summary>
	/// A localization string, keyed by its contentuid handle.
	/// </summary>
	LocaHandle,
	/// <summary>
	/// A RootTemplates GameObjects node (a character, item or other template), keyed by MapKey.
	/// </summary>
	RootTemplate
}
