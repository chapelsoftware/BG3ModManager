namespace DivinityModManager.Models.Merging;

/// <summary>
/// A mod whose version differs between a patch's manifest and the local mods.
/// </summary>
public class MergePatchVersionMismatch
{
	public MergePatchInput Expected { get; set; }
	public MergePatchInput Local { get; set; }

	public override string ToString() => $"[MergePatchVersionMismatch] ModName({Expected?.ModName}) Expected({Expected?.Version64}) Local({Local?.Version64})";
}

/// <summary>
/// The differences between the mods a merge patch was built from and the local load order, e.g. for an imported patch.
/// </summary>
public class MergePatchManifestComparison
{
	/// <summary>
	/// Mods the patch was built with that aren't in the local load order.
	/// </summary>
	public List<MergePatchInput> Missing { get; set; }

	/// <summary>
	/// Mods in the local load order that the patch wasn't built with.
	/// </summary>
	public List<MergePatchInput> Extra { get; set; }

	public List<MergePatchVersionMismatch> VersionMismatches { get; set; }

	/// <summary>
	/// True if the mods both lists have are in a different order.
	/// </summary>
	public bool OrderDiffers { get; set; }

	public bool IsMatch => Missing.Count == 0 && Extra.Count == 0 && VersionMismatches.Count == 0 && !OrderDiffers;

	public override string ToString() => $"[MergePatchManifestComparison] Missing({Missing.Count}) Extra({Extra.Count}) VersionMismatches({VersionMismatches.Count}) OrderDiffers({OrderDiffers})";

	public MergePatchManifestComparison()
	{
		Missing = new List<MergePatchInput>();
		Extra = new List<MergePatchInput>();
		VersionMismatches = new List<MergePatchVersionMismatch>();
	}
}
