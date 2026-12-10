namespace DivinityModManager.Models.Merging;

/// <summary>
/// One mod's (or the base game's) version of a record.
/// </summary>
public class MergeRecordLayer
{
	/// <summary>
	/// The UUID used for base game layers in place of a mod UUID.
	/// </summary>
	public const string BaseGameUUID = "BaseGame";

	public string ModUUID { get; set; }
	public string ModName { get; set; }
	public MergeRecord Record { get; set; }

	public bool IsBaseGame => ModUUID == BaseGameUUID;

	public override string ToString() => $"[MergeRecordLayer] ModName({ModName}) Record({Record?.Id})";

	public MergeRecordLayer()
	{
		ModUUID = "";
		ModName = "";
	}
}
