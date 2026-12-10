namespace DivinityModManager.Models.Merging;

/// <summary>
/// Written into the patch as Mods/&lt;Folder&gt;/BG3MM_MergePatch.json, so BG3MM can recognise the patch and tell when it's stale.
/// </summary>
public class MergePatchManifest
{
	public string GeneratorVersion { get; set; }

	/// <summary>
	/// A hash of the effective load order the patch was built for.
	/// </summary>
	public string OrderHash { get; set; }

	/// <summary>
	/// The inputs, in load order (base game first).
	/// </summary>
	public List<MergePatchInput> Inputs { get; set; }

	/// <summary>
	/// The patch's UUID, folder and Version64. MergePatchFileBuilder writes them from the identity; they're filled when a manifest is read back.
	/// </summary>
	public string PatchUUID { get; set; }
	public string PatchFolder { get; set; }
	public long Version64 { get; set; }

	public override string ToString() => $"[MergePatchManifest] GeneratorVersion({GeneratorVersion}) OrderHash({OrderHash}) Inputs({Inputs.Count})";

	public MergePatchManifest()
	{
		GeneratorVersion = "";
		OrderHash = "";
		PatchUUID = "";
		PatchFolder = "";
		Inputs = new List<MergePatchInput>();
	}
}
