namespace DivinityModManager.Models.Merging;

/// <summary>
/// A record that two or more mods change, as found by LayeredRecordStore. The input for merging one record.
/// Base and every contender's record are flat: stats self-using chains are already applied.
/// </summary>
public class MergeConflictSet
{
	public MergeRecordKind Kind { get; set; }
	public string Key { get; set; }

	/// <summary>
	/// The record as the game sees it before the first competing mod: the base game layers plus any earlier mods
	/// that define the record without changing it. Null if nothing defines the record before the contenders.
	/// </summary>
	public MergeRecord Base { get; set; }

	/// <summary>
	/// The mods folded into Base because their version doesn't change it, in load order.
	/// </summary>
	public List<string> BaseModUUIDs { get; set; }

	/// <summary>
	/// Each competing mod's version, in load order. Each record is that mod's definitions applied on top of Base.
	/// </summary>
	public List<MergeRecordLayer> Contenders { get; set; }

	public string RecordId => $"{Kind}:{Key}";

	/// <summary>
	/// Creates the result the merge engine fills in, with Base and the contenders set.
	/// </summary>
	public MergeRecordResult CreateResult()
	{
		return new MergeRecordResult
		{
			Kind = Kind,
			Key = Key,
			Base = Base,
			Contenders = Contenders.ToList()
		};
	}

	public override string ToString() => $"[MergeConflictSet] RecordId({RecordId}) Contenders({Contenders.Count})";

	public MergeConflictSet()
	{
		Key = "";
		BaseModUUIDs = new List<string>();
		Contenders = new List<MergeRecordLayer>();
	}
}
