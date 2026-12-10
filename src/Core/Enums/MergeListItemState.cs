namespace DivinityModManager;

/// <summary>
/// What happened to one item of a list-like field (or one child node) when the competing mods' versions were combined.
/// </summary>
public enum MergeListItemState
{
	/// <summary>
	/// In the base version, and no mod removes it.
	/// </summary>
	Kept,
	/// <summary>
	/// Not in the base version; one or more mods add it.
	/// </summary>
	Added,
	/// <summary>
	/// In the base version, but one or more mods remove it.
	/// </summary>
	Removed
}
