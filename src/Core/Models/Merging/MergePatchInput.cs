namespace DivinityModManager.Models.Merging;

/// <summary>
/// The fingerprint of one input to the merge patch (a mod pak or the base game), stored in the patch manifest.
/// </summary>
public class MergePatchInput
{
	/// <summary>
	/// The mod UUID, or MergeRecordLayer.BaseGameUUID for the base game.
	/// </summary>
	public string ModUUID { get; set; }
	public string ModName { get; set; }
	public long Version64 { get; set; }

	/// <summary>
	/// An opaque value that changes when the input changes, e.g. a hash of the pak's size, time and contents.
	/// </summary>
	public string Fingerprint { get; set; }

	public override string ToString() => $"[MergePatchInput] ModName({ModName}) ModUUID({ModUUID}) Fingerprint({Fingerprint})";

	public MergePatchInput()
	{
		ModUUID = "";
		ModName = "";
		Fingerprint = "";
	}
}
