namespace DivinityModManager.Models.Merging;

/// <summary>
/// A mod that merges other mods' changes on its own, such as the Compatibility Framework.
/// </summary>
public class MergeCooperativeMod
{
	public string UUID { get; set; }
	public string Name { get; set; }

	/// <summary>
	/// True if the mod should load after the merge patch.
	/// </summary>
	public bool LoadAfterPatch { get; set; }

	public string Notes { get; set; }

	public override string ToString() => $"[MergeCooperativeMod] Name({Name}) UUID({UUID})";

	public MergeCooperativeMod()
	{
		UUID = "";
		Name = "";
		Notes = "";
	}
}
