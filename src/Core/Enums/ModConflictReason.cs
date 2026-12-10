namespace DivinityModManager;

public enum ModConflictReason
{
	/// <summary>
	/// Unrelated mods in the load order. The mod loaded last wins.
	/// </summary>
	Overlap,
	/// <summary>
	/// The winning mod depends on every other mod involved, so the override is intended.
	/// </summary>
	Patch,
	/// <summary>
	/// A force-loaded pak (one that overrides base game folders) is involved, so the load order doesn't decide the winner.
	/// </summary>
	ForceLoaded
}
