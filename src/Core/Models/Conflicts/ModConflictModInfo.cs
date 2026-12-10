namespace DivinityModManager.Models.Conflicts;

/// <summary>
/// The parts of a mod that conflict detection needs.
/// Conflict detection doesn't use DivinityModData directly, so it can be tested without the UI.
/// </summary>
public class ModConflictModInfo
{
	public string UUID { get; set; }
	public string Name { get; set; }

	/// <summary>
	/// The paths of the files in the mod's pak.
	/// </summary>
	public HashSet<string> Files { get; set; }

	/// <summary>
	/// The UUIDs of the mods this mod depends on.
	/// </summary>
	public HashSet<string> Dependencies { get; set; }

	/// <summary>
	/// The mod overrides base game folders, so the game loads it regardless of the load order.
	/// </summary>
	public bool IsForceLoaded { get; set; }

	public override string ToString() => $"[ModConflictModInfo] Name({Name}) UUID({UUID})";

	public ModConflictModInfo()
	{
		UUID = "";
		Name = "";
		Files = new HashSet<string>();
		Dependencies = new HashSet<string>();
	}
}
