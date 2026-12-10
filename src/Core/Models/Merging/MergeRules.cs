namespace DivinityModManager.Models.Merging;

/// <summary>
/// How the merge patch combines records: which fields are lists, how child nodes are matched, and which mods cooperate on their own.
/// The defaults are in MergeRulesLoader.CreateDefault, and Resources/MergeRules.json holds the same rules so they can be tuned without a rebuild.
/// </summary>
public class MergeRules
{
	/// <summary>
	/// Bumped when the meaning of the rules changes.
	/// </summary>
	public int Version { get; set; }

	/// <summary>
	/// Mods that merge their changes on their own (at runtime), so their data never needs merging.
	/// </summary>
	public List<MergeCooperativeMod> CooperativeMods { get; set; }

	/// <summary>
	/// Paths (globs, as in the pak) whose presence marks a mod as cooperative, e.g. a Compatibility Framework config.
	/// </summary>
	public List<string> CooperativeConfigPaths { get; set; }

	/// <summary>
	/// The loca record field holding the text.
	/// </summary>
	public string LocaTextField { get; set; }

	/// <summary>
	/// The loca record field holding the handle version.
	/// </summary>
	public string LocaVersionField { get; set; }

	public List<MergeKindRules> Kinds { get; set; }

	public MergeKindRules GetKindRules(MergeRecordKind kind) => Kinds.FirstOrDefault(x => x.Kind == kind);

	public MergeListFieldRule GetListField(MergeRecordKind kind, string fieldName) => GetKindRules(kind)?.ListFields.FirstOrDefault(x => x.Name == fieldName);

	public bool IsCooperativeMod(string modUUID) => !String.IsNullOrEmpty(modUUID) && CooperativeMods.Any(x => x.UUID == modUUID);

	public override string ToString() => $"[MergeRules] Version({Version}) Kinds({Kinds.Count})";

	public MergeRules()
	{
		CooperativeMods = new List<MergeCooperativeMod>();
		CooperativeConfigPaths = new List<string>();
		LocaTextField = "Text";
		LocaVersionField = "Version";
		Kinds = new List<MergeKindRules>();
	}
}
