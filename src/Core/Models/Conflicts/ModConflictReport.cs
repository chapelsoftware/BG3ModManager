namespace DivinityModManager.Models.Conflicts;

public class ModConflictReport
{
	private readonly Dictionary<string, List<ModConflictEntry>> _entriesByMod = new Dictionary<string, List<ModConflictEntry>>();

	/// <summary>
	/// Every conflict found, including ones hidden by the conflict rules.
	/// </summary>
	public List<ModConflictEntry> AllEntries { get; private set; }

	/// <summary>
	/// Conflicts that aren't hidden, most severe first.
	/// </summary>
	public List<ModConflictEntry> Entries { get; private set; }

	public IEnumerable<string> ModsWithConflicts => _entriesByMod.Keys;

	public List<ModConflictEntry> GetEntriesForMod(string uuid)
	{
		if (uuid != null && _entriesByMod.TryGetValue(uuid, out var entries))
		{
			return entries;
		}
		return new List<ModConflictEntry>();
	}

	public ModConflictSummary GetSummaryForMod(string uuid)
	{
		return new ModConflictSummary
		{
			UUID = uuid,
			Entries = GetEntriesForMod(uuid)
		};
	}

	public ModConflictReport(IEnumerable<ModConflictEntry> entries)
	{
		AllEntries = entries
			.OrderByDescending(x => x.Severity)
			.ThenBy(x => x.Kind)
			.ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
			.ToList();
		Entries = AllEntries.Where(x => x.Severity != ModConflictSeverity.Hidden).ToList();

		foreach (var entry in Entries)
		{
			foreach (var mod in entry.Mods)
			{
				if (!_entriesByMod.TryGetValue(mod.UUID, out var modEntries))
				{
					modEntries = new List<ModConflictEntry>();
					_entriesByMod.Add(mod.UUID, modEntries);
				}
				modEntries.Add(entry);
			}
		}
	}

	public ModConflictReport() : this(Enumerable.Empty<ModConflictEntry>()) { }
}
