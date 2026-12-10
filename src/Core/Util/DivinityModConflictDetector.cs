using DivinityModManager.Models.Conflicts;

namespace DivinityModManager.Util;

/// <summary>
/// Finds files that more than one active mod provides.
/// The game only uses one copy of each file. Between mods in the load order, the mod loaded last wins.
/// </summary>
public static class DivinityModConflictDetector
{
	/// <param name="orderedMods">
	/// The active mods in the order the game loads them, i.e. the result of DivinityModDataLoader.BuildOutputList,
	/// which includes the adventure mod and any dependencies added on export.
	/// </param>
	/// <param name="forceLoadedMods">Paks that override base game folders, which the game loads regardless of the load order.</param>
	/// <param name="rules">The conflicts to hide. Uses the default rules if null.</param>
	public static ModConflictReport FindFileConflicts(IEnumerable<ModConflictModInfo> orderedMods, IEnumerable<ModConflictModInfo> forceLoadedMods = null, ModConflictRules rules = null)
	{
		rules ??= new ModConflictRules();

		var mods = GetModsInLoadOrder(orderedMods, forceLoadedMods);
		var dependencies = GetAllDependencies(mods);

		// Path -> the mods that have it, in load order. The key keeps the first mod's spelling of the path.
		var modsByPath = new Dictionary<string, List<ModConflictModInfo>>(ModConflictRules.PathComparer);

		foreach (var mod in mods)
		{
			var modPaths = new HashSet<string>(ModConflictRules.PathComparer);
			foreach (var file in mod.Files)
			{
				var path = ModConflictRules.NormalizePath(file);
				if (path == "" || !modPaths.Add(path))
				{
					continue;
				}

				if (!modsByPath.TryGetValue(path, out var pathMods))
				{
					pathMods = new List<ModConflictModInfo>();
					modsByPath.Add(path, pathMods);
				}
				pathMods.Add(mod);
			}
		}

		var entries = new List<ModConflictEntry>();
		foreach (var kvp in modsByPath)
		{
			if (kvp.Value.Count > 1)
			{
				entries.Add(CreateEntry(kvp.Key, kvp.Value, dependencies, rules));
			}
		}
		return new ModConflictReport(entries);
	}

	private static List<ModConflictModInfo> GetModsInLoadOrder(IEnumerable<ModConflictModInfo> orderedMods, IEnumerable<ModConflictModInfo> forceLoadedMods)
	{
		var mods = new List<ModConflictModInfo>();
		var added = new HashSet<string>();

		if (orderedMods != null)
		{
			foreach (var mod in orderedMods)
			{
				if (mod != null && added.Add(mod.UUID))
				{
					mods.Add(mod);
				}
			}
		}

		if (forceLoadedMods != null)
		{
			// Force-loaded paks have no place in the load order, so sort them by name to keep the results stable.
			foreach (var mod in forceLoadedMods.Where(x => x != null).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.UUID))
			{
				if (added.Add(mod.UUID))
				{
					mods.Add(mod);
				}
			}
		}

		return mods;
	}

	private static ModConflictEntry CreateEntry(string path, List<ModConflictModInfo> mods, Dictionary<string, HashSet<string>> dependencies, ModConflictRules rules)
	{
		var entry = new ModConflictEntry
		{
			Kind = ModConflictKind.File,
			Key = path,
			Mods = mods
		};

		if (mods.Any(x => x.IsForceLoaded))
		{
			entry.Reason = ModConflictReason.ForceLoaded;
			entry.Severity = ModConflictSeverity.Warning;
		}
		else
		{
			entry.Winner = mods.Last();
			var winnerDependencies = dependencies[entry.Winner.UUID];
			var isPatch = mods.Take(mods.Count - 1).All(x => winnerDependencies.Contains(x.UUID));
			entry.Reason = isPatch ? ModConflictReason.Patch : ModConflictReason.Overlap;
			entry.Severity = isPatch ? ModConflictSeverity.Info : ModConflictSeverity.Warning;
		}

		if (rules.IsIgnored(path))
		{
			entry.Severity = ModConflictSeverity.Hidden;
		}

		return entry;
	}

	/// <summary>
	/// For each mod, the UUIDs of every mod it depends on, directly or through other mods in the list.
	/// </summary>
	private static Dictionary<string, HashSet<string>> GetAllDependencies(List<ModConflictModInfo> mods)
	{
		var modsByUUID = mods.ToDictionary(x => x.UUID);
		var result = new Dictionary<string, HashSet<string>>();

		foreach (var mod in mods)
		{
			var all = new HashSet<string>();
			var pending = new Stack<ModConflictModInfo>();
			pending.Push(mod);

			while (pending.Count > 0)
			{
				foreach (var uuid in pending.Pop().Dependencies)
				{
					// Add returns false for a mod already seen, which also stops dependency loops.
					if (all.Add(uuid) && modsByUUID.TryGetValue(uuid, out var dependency))
					{
						pending.Push(dependency);
					}
				}
			}
			result.Add(mod.UUID, all);
		}
		return result;
	}
}
