namespace DivinityModManager.Models.Merging;

/// <summary>
/// The merge outcome for one record that two or more mods change.
/// </summary>
public class MergeRecordResult
{
	public MergeRecordKind Kind { get; set; }
	public string Key { get; set; }

	/// <summary>
	/// The record before the competing mods, or null if the record is new (no base game or earlier version).
	/// </summary>
	public MergeRecord Base { get; set; }

	/// <summary>
	/// Each competing mod's version, in load order.
	/// </summary>
	public List<MergeRecordLayer> Contenders { get; set; }

	/// <summary>
	/// The record written to the patch. Null if the record can't be merged and is left to load order.
	/// </summary>
	public MergeRecord Merged { get; set; }

	public List<MergeFieldResult> Fields { get; set; }

	/// <summary>
	/// The status needing the most attention among the fields.
	/// </summary>
	public MergeStatus Status => Fields.Count > 0 ? Fields.Max(x => x.Status) : MergeStatus.Unchanged;

	public string Explanation { get; set; }

	public string Id => $"{Kind}:{Key}";

	public override string ToString() => $"[MergeRecordResult] Kind({Kind}) Key({Key}) Status({Status})";

	public MergeRecordResult()
	{
		Key = "";
		Contenders = new List<MergeRecordLayer>();
		Fields = new List<MergeFieldResult>();
		Explanation = "";
	}
}
