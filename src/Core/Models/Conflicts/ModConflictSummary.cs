namespace DivinityModManager.Models.Conflicts;

/// <summary>
/// How one mod is affected by the conflicts in a report.
/// </summary>
public class ModConflictSummary
{
	public string UUID { get; set; }

	/// <summary>
	/// Every visible conflict the mod is part of.
	/// </summary>
	public List<ModConflictEntry> Entries { get; set; }

	/// <summary>
	/// Conflicts this mod wins.
	/// </summary>
	public List<ModConflictEntry> Overrides => Entries.Where(x => x.Winner != null && x.Winner.UUID == UUID).ToList();

	/// <summary>
	/// Conflicts another mod wins.
	/// </summary>
	public List<ModConflictEntry> OverriddenBy => Entries.Where(x => x.Winner != null && x.Winner.UUID != UUID).ToList();

	/// <summary>
	/// Conflicts where the winner can't be determined (force-loaded paks are involved).
	/// </summary>
	public List<ModConflictEntry> Undetermined => Entries.Where(x => x.Winner == null).ToList();

	public ModConflictSeverity HighestSeverity => Entries.Count > 0 ? Entries.Max(x => x.Severity) : ModConflictSeverity.Hidden;

	public ModConflictSummary()
	{
		UUID = "";
		Entries = new List<ModConflictEntry>();
	}
}
