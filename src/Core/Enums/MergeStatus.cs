namespace DivinityModManager;

/// <summary>
/// How a merged record or field got its value. Ordered from least to most attention needed.
/// </summary>
public enum MergeStatus
{
	/// <summary>
	/// Only one mod changed it, so its value is used as-is.
	/// </summary>
	Unchanged,
	/// <summary>
	/// Several mods changed it in compatible ways, and the changes were combined.
	/// </summary>
	AutoMerged,
	/// <summary>
	/// The mods disagreed and the user picked a value, which is remembered.
	/// </summary>
	UserResolved,
	/// <summary>
	/// The mods disagreed and the user chose to let the mod loaded last win.
	/// </summary>
	DefaultedToLaterMod,
	/// <summary>
	/// Can't be merged (e.g. a code-like field), so one mod's value is used. Shown so the user knows.
	/// </summary>
	PickedWinner,
	/// <summary>
	/// The mods disagreed and the user hasn't chosen yet.
	/// </summary>
	NeedsDecision
}
