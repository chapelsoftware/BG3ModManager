using DivinityModManager.Controls;
using DivinityModManager.Models.Conflicts;
using DivinityModManager.Util;

using DynamicData.Binding;

using System.Windows;

namespace DivinityModManager.ViewModels;

/// <summary>
/// One row in the mod conflicts window.
/// </summary>
public class ModConflictEntryViewData
{
	public ModConflictSeverity Severity { get; set; }
	public string FilePath { get; set; }
	public string Winner { get; set; }
	public string OtherMods { get; set; }
	public ModConflictEntry Entry { get; set; }

	public override string ToString() => $"[ModConflictEntryViewData] Severity({Severity}) FilePath({FilePath}) Winner({Winner})";
}

/// <summary>
/// An entry in the mod filter of the mod conflicts window. An empty UUID shows every mod.
/// </summary>
public class ModConflictModFilter
{
	public string UUID { get; set; }
	public string Name { get; set; }

	public override string ToString() => $"[ModConflictModFilter] Name({Name}) UUID({UUID})";
}

public class ModConflictsWindowViewModel : ReactiveObject
{
	private static readonly ModConflictModFilter _allModsFilter = new ModConflictModFilter { UUID = "", Name = "All Mods" };

	public ModConflictSeverity[] Severities { get; } = new ModConflictSeverity[] { ModConflictSeverity.Info, ModConflictSeverity.Warning, ModConflictSeverity.Error };

	[Reactive] public ModConflictReport Report { get; set; }
	[Reactive] public bool IsEnabled { get; set; }
	[Reactive] public ModConflictSeverity MinimumSeverity { get; set; }
	[Reactive] public ModConflictModFilter SelectedMod { get; set; }
	[Reactive] public string StatusText { get; private set; }

	public ObservableCollectionExtended<ModConflictModFilter> Mods { get; } = new ObservableCollectionExtended<ModConflictModFilter>();
	public ObservableCollectionExtended<ModConflictEntryViewData> Entries { get; } = new ObservableCollectionExtended<ModConflictEntryViewData>();

	public RxCommandUnit CopyReportCommand { get; private set; }

	private void UpdateMods(ModConflictReport report)
	{
		var lastUUID = SelectedMod?.UUID;
		var modFilters = report.Entries.SelectMany(x => x.Mods)
			.GroupBy(x => x.UUID)
			.Select(x => new ModConflictModFilter { UUID = x.Key, Name = x.First().Name })
			.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
			.ToList();
		modFilters.Insert(0, _allModsFilter);

		using (Mods.SuspendNotifications())
		{
			Mods.Clear();
			Mods.AddRange(modFilters);
		}
		SelectedMod = modFilters.FirstOrDefault(x => x.UUID == lastUUID) ?? _allModsFilter;
	}

	private void UpdateEntries()
	{
		var report = Report;
		var uuid = SelectedMod?.UUID;
		var entries = String.IsNullOrEmpty(uuid) ? report.Entries : report.GetEntriesForMod(uuid);
		var visibleEntries = entries.Where(x => x.Severity >= MinimumSeverity).Select(x => new ModConflictEntryViewData
		{
			Severity = x.Severity,
			FilePath = x.Key,
			Winner = DivinityModConflictFormatter.GetWinnerText(x),
			OtherMods = DivinityModConflictFormatter.GetOtherModsText(x),
			Entry = x
		}).ToList();

		using (Entries.SuspendNotifications())
		{
			Entries.Clear();
			Entries.AddRange(visibleEntries);
		}

		if (!IsEnabled)
		{
			StatusText = "Conflict detection is turned off. Turn on 'Detect Mod File Conflicts' in the preferences.";
		}
		else if (report.Entries.Count == 0)
		{
			StatusText = "No mod file conflicts found.";
		}
		else
		{
			StatusText = $"Showing {visibleEntries.Count} of {report.Entries.Count} conflicts. The mod loaded last wins, except where force-loaded paks are involved.";
		}
	}

	public ModConflictsWindowViewModel(AlertBar alert)
	{
		Report = new ModConflictReport();
		IsEnabled = true;
		MinimumSeverity = ModConflictSeverity.Info;
		SelectedMod = _allModsFilter;
		Mods.Add(_allModsFilter);

		this.WhenAnyValue(x => x.Report).WhereNotNull().ObserveOn(RxApp.MainThreadScheduler).Subscribe(UpdateMods);

		this.WhenAnyValue(x => x.Report, x => x.MinimumSeverity, x => x.SelectedMod, x => x.IsEnabled)
			.Where(x => x.Item1 != null)
			.Throttle(TimeSpan.FromMilliseconds(50))
			.ObserveOn(RxApp.MainThreadScheduler)
			.Subscribe(_ => UpdateEntries());

		CopyReportCommand = ReactiveCommand.Create(() =>
		{
			var text = DivinityModConflictFormatter.GetReportText(Entries.Select(x => x.Entry));
			Clipboard.SetText(text);
			alert.SetSuccessAlert($"Copied {Entries.Count} conflicts to the clipboard.");
		});
	}
}
