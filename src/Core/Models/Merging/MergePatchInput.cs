namespace DivinityModManager.Models.Merging;

/// <summary>
/// One mod in the effective load order, as the staleness check sees it.
/// </summary>
public class MergePatchInput
{
	public string UUID { get; set; }
	public string Name { get; set; }
	public string Folder { get; set; }
	public ulong Version { get; set; }

	/// <summary>
	/// The pak's path, or empty for mods without a pak (editor projects).
	/// </summary>
	public string PakPath { get; set; }

	/// <summary>
	/// The pak and any extra parts (Name_1.pak, ...). Only size and modified time are used for staleness.
	/// </summary>
	public List<MergeInputFingerprint> PakFingerprints { get; set; }

	/// <summary>
	/// True if the pak has files the merge reads (stats, lists, progressions, loca, ...).
	/// </summary>
	public bool HasMergeData { get; set; }

	public MergePatchManifestMod ToManifestMod(bool contributes)
	{
		var pak = PakFingerprints.FirstOrDefault();
		return new MergePatchManifestMod
		{
			UUID = UUID,
			Name = Name,
			Folder = Folder,
			Version = Version,
			PakFileName = String.IsNullOrEmpty(PakPath) ? "" : Path.GetFileName(PakPath),
			PakSize = pak?.Size ?? 0,
			PakHash = pak?.Hash ?? "",
			Contributes = contributes
		};
	}

	public override string ToString() => $"[MergePatchInput] Name({Name}) UUID({UUID}) Version({Version}) HasMergeData({HasMergeData})";

	public MergePatchInput()
	{
		UUID = "";
		Name = "";
		Folder = "";
		PakPath = "";
		PakFingerprints = new List<MergeInputFingerprint>();
	}
}
