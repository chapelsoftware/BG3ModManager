namespace DivinityModManager.Models.Conflicts;

/// <summary>
/// One thing (such as a file path) that more than one mod provides.
/// </summary>
public class ModConflictEntry
{
	public ModConflictKind Kind { get; set; }

	/// <summary>
	/// What the mods are competing over, such as the file path.
	/// </summary>
	public string Key { get; set; }

	/// <summary>
	/// The mods providing the key. Mods in the load order come first, in load order, then force-loaded paks by name.
	/// </summary>
	public List<ModConflictModInfo> Mods { get; set; }

	/// <summary>
	/// The mod whose version the game uses, or null if that can't be determined.
	/// </summary>
	public ModConflictModInfo Winner { get; set; }

	public ModConflictSeverity Severity { get; set; }
	public ModConflictReason Reason { get; set; }

	public IEnumerable<ModConflictModInfo> Losers => Winner != null ? Mods.Where(x => x != Winner) : Enumerable.Empty<ModConflictModInfo>();

	public override string ToString() => $"[ModConflictEntry] Kind({Kind}) Key({Key}) Severity({Severity}) Reason({Reason}) Winner({Winner?.Name})";

	public ModConflictEntry()
	{
		Key = "";
		Mods = new List<ModConflictModInfo>();
	}
}
