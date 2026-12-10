namespace DivinityModManager.Models.Merging;

/// <summary>
/// One mod in the effective load order the merge patch is built from, as the staleness check sees it.
/// </summary>
public class MergePatchSourceMod
{
	public string UUID { get; set; }
	public string Name { get; set; }
	public string Folder { get; set; }
	public long Version64 { get; set; }

	/// <summary>
	/// The pak's path, or empty for mods without a pak (editor projects).
	/// </summary>
	public string PakPath { get; set; }

	/// <summary>
	/// The pak and any extra parts (Name_1.pak, ...). Only file name, size and modified time are used.
	/// </summary>
	public List<MergeInputFingerprint> PakFingerprints { get; set; }

	/// <summary>
	/// True if the pak has files the merge reads.
	/// </summary>
	public bool HasMergeData { get; set; }

	public override string ToString() => $"[MergePatchSourceMod] Name({Name}) UUID({UUID}) Version64({Version64}) HasMergeData({HasMergeData})";

	public MergePatchSourceMod()
	{
		UUID = "";
		Name = "";
		Folder = "";
		PakPath = "";
		PakFingerprints = new List<MergeInputFingerprint>();
	}
}
