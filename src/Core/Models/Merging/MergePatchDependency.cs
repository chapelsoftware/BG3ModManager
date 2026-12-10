namespace DivinityModManager.Models.Merging;

/// <summary>
/// A mod listed in the merge patch's meta.lsx Dependencies.
/// </summary>
public class MergePatchDependency
{
	public string UUID { get; set; }
	public string Folder { get; set; }
	public string Name { get; set; }
	public long Version64 { get; set; }

	/// <summary>
	/// Usually empty: the game doesn't require it.
	/// </summary>
	public string MD5 { get; set; }

	public override string ToString() => $"[MergePatchDependency] Name({Name}) UUID({UUID}) Version64({Version64})";

	public MergePatchDependency()
	{
		UUID = "";
		Folder = "";
		Name = "";
		MD5 = "";
	}
}
