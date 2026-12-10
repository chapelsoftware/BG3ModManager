using DivinityModManager.Models;
using DivinityModManager.Models.Conflicts;
using DivinityModManager.Util;

namespace DivinityModManager.AppServices;

/// <summary>
/// Runs file conflict detection for the active mods and shows the results on each mod.
/// Detection uses the file lists already read from each pak, so it's cheap enough to repeat whenever the load order changes.
/// </summary>
public class ModConflictService : ReactiveObject
{
	private readonly List<DivinityModData> _flaggedMods = new List<DivinityModData>();
	private int _lastCheckId = 0;

	/// <summary>
	/// The results of the latest check. Set on the main thread.
	/// </summary>
	[Reactive] public ModConflictReport Report { get; private set; }

	public ModConflictRules Rules { get; set; }

	public static ModConflictModInfo ToModInfo(DivinityModData mod, bool isForceLoaded)
	{
		return new ModConflictModInfo
		{
			UUID = mod.UUID,
			Name = mod.DisplayName,
			// Editor projects have no file list
			Files = mod.Files ?? new HashSet<string>(),
			Dependencies = mod.Dependencies.Keys.ToHashSet(),
			IsForceLoaded = isForceLoaded
		};
	}

	/// <summary>
	/// Finds the conflicts between the given mods in the background, then updates Report and the mods' DataConflict properties.
	/// Call from the main thread. If another check starts before this one finishes, this one's results are discarded.
	/// </summary>
	/// <param name="orderedMods">The mods in the order the game loads them (DivinityModDataLoader.BuildOutputList).</param>
	/// <param name="forceLoadedMods">Override paks the game loads regardless of the load order.</param>
	public void Check(IEnumerable<DivinityModData> orderedMods, IEnumerable<DivinityModData> forceLoadedMods)
	{
		var checkId = ++_lastCheckId;

		var modsByUUID = new Dictionary<string, DivinityModData>();
		var ordered = new List<ModConflictModInfo>();
		var forced = new List<ModConflictModInfo>();
		foreach (var mod in orderedMods)
		{
			if (modsByUUID.TryAdd(mod.UUID, mod))
			{
				ordered.Add(ToModInfo(mod, false));
			}
		}
		foreach (var mod in forceLoadedMods)
		{
			if (modsByUUID.TryAdd(mod.UUID, mod))
			{
				forced.Add(ToModInfo(mod, true));
			}
		}
		var rules = Rules;

		Observable.Start(() => DivinityModConflictDetector.FindFileConflicts(ordered, forced, rules), RxApp.TaskpoolScheduler)
			.ObserveOn(RxApp.MainThreadScheduler)
			.Subscribe(report =>
			{
				if (checkId == _lastCheckId)
				{
					ApplyReport(report, modsByUUID);
				}
			}, ex =>
			{
				DivinityApp.Log($"Error checking for mod file conflicts:\n{ex}");
			});
	}

	/// <summary>
	/// Removes all conflict results, such as when conflict detection is turned off.
	/// </summary>
	public void Clear()
	{
		++_lastCheckId;
		ApplyReport(new ModConflictReport(), new Dictionary<string, DivinityModData>());
	}

	private void ApplyReport(ModConflictReport report, Dictionary<string, DivinityModData> modsByUUID)
	{
		var flaggedMods = new List<DivinityModData>();
		foreach (var uuid in report.ModsWithConflicts)
		{
			if (modsByUUID.TryGetValue(uuid, out var mod))
			{
				var summary = report.GetSummaryForMod(uuid);
				mod.DataConflictSeverity = summary.HighestSeverity;
				mod.DataConflictToolTip = DivinityModConflictFormatter.GetToolTipText(summary);
				flaggedMods.Add(mod);
			}
		}

		foreach (var mod in _flaggedMods.Except(flaggedMods))
		{
			mod.DataConflictSeverity = ModConflictSeverity.Hidden;
			mod.DataConflictToolTip = "";
		}
		_flaggedMods.Clear();
		_flaggedMods.AddRange(flaggedMods);

		Report = report;
	}

	public ModConflictService()
	{
		Report = new ModConflictReport();
	}
}
