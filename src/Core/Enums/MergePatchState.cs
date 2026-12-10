namespace DivinityModManager;

/// <summary>
/// Whether the generated merge patch matches the current load order and mods.
/// </summary>
public enum MergePatchState
{
	/// <summary>
	/// The merge patch feature is turned off in the preferences.
	/// </summary>
	Disabled,
	/// <summary>
	/// The patch hasn't been checked yet, or is being checked.
	/// </summary>
	Unknown,
	/// <summary>
	/// There's no patch pak in the Mods folder.
	/// </summary>
	NotBuilt,
	/// <summary>
	/// The patch is installed but not in the active load order.
	/// </summary>
	Inactive,
	/// <summary>
	/// The patch was built from the current load order, mods, base game data and decisions.
	/// </summary>
	UpToDate,
	/// <summary>
	/// Something the patch was built from has changed, so it needs rebuilding.
	/// </summary>
	Stale,
	/// <summary>
	/// The patch was imported from another player (Import Patch...) and matches the local mods.
	/// </summary>
	Imported,
	/// <summary>
	/// The patch was imported from another player and doesn't match the local mods.
	/// </summary>
	ImportedMismatch
}
