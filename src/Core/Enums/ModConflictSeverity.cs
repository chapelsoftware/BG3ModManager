namespace DivinityModManager;

public enum ModConflictSeverity
{
	/// <summary>
	/// Filtered out by the conflict rules.
	/// </summary>
	Hidden,
	/// <summary>
	/// Expected, such as a patch overriding the mod it depends on.
	/// </summary>
	Info,
	/// <summary>
	/// Probably unintended: one mod silently replaces another mod's content.
	/// </summary>
	Warning,
	/// <summary>
	/// Known to break things.
	/// </summary>
	Error
}
