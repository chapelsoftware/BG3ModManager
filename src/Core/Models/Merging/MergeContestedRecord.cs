namespace DivinityModManager.Models.Merging;

/// <summary>
/// The input for merging one record: the version before the competing mods, and each competing mod's version.
/// </summary>
public class MergeContestedRecord
{
	/// <summary>
	/// The record before the competing mods (base game plus earlier non-competing mods), already flattened. Null if the record is new.
	/// </summary>
	public MergeRecord Base { get; set; }

	/// <summary>
	/// Each competing mod's version, in load order, already flattened.
	/// </summary>
	public List<MergeRecordLayer> Contenders { get; set; }

	public MergeRecord AnyRecord => Base ?? Contenders.Select(x => x.Record).FirstOrDefault(x => x != null);

	public override string ToString() => $"[MergeContestedRecord] Record({AnyRecord?.Id}) Contenders({Contenders.Count})";

	public MergeContestedRecord()
	{
		Contenders = new List<MergeRecordLayer>();
	}
}
