using DivinityModManager.AppServices;
using DivinityModManager.Controls;
using DivinityModManager.Models.Merging;
using DivinityModManager.Util;
using DivinityModManager.Util.Merging;

using DynamicData.Binding;

using System.Windows;

namespace DivinityModManager.ViewModels;

/// <summary>
/// A record in the tree of the Merge Patch window.
/// </summary>
public class MergeRecordViewData : ReactiveObject
{
	public MergeRecordResult Result { get; set; }

	[Reactive] public string Title { get; set; }
	[Reactive] public string StatusSymbol { get; set; }
	[Reactive] public MergeStatus Status { get; set; }
	[Reactive] public string ToolTip { get; set; }

	public void Refresh()
	{
		Title = MergePatchReportFormatter.GetRecordTitle(Result);
		Status = Result.Status;
		StatusSymbol = MergePatchReportFormatter.GetStatusSymbol(Status);
		ToolTip = $"{MergePatchReportFormatter.GetStatusLabel(Status)}\n{Result.Explanation}".Trim();
	}

	public override string ToString() => $"[MergeRecordViewData] Title({Title}) Status({Status})";

	public MergeRecordViewData(MergeRecordResult result)
	{
		Result = result;
		Refresh();
	}
}

/// <summary>
/// A data type in the tree of the Merge Patch window, with counts by status.
/// </summary>
public class MergeRecordGroupViewData : ReactiveObject
{
	public MergeRecordKind Kind { get; set; }
	[Reactive] public string Header { get; set; }
	[Reactive] public bool IsExpanded { get; set; }
	public ObservableCollectionExtended<MergeRecordViewData> Records { get; } = new ObservableCollectionExtended<MergeRecordViewData>();

	public void RefreshHeader()
	{
		var counts = MergePatchReportFormatter.GetStatusCounts(Records.Select(x => x.Result));
		var parts = counts.Where(x => x.Value > 0 && x.Key != MergeStatus.Unchanged).OrderBy(x => x.Key)
			.Select(x => $"{MergePatchReportFormatter.GetStatusSymbol(x.Key)} {x.Value}");
		Header = $"{MergePatchReportFormatter.GetKindLabel(Kind)} ({Records.Count})   {String.Join("  ", parts)}";
	}

	public override string ToString() => $"[MergeRecordGroupViewData] Kind({Kind}) Records({Records.Count})";
}

/// <summary>
/// A mod column in the field grid.
/// </summary>
public class MergeModColumnViewData
{
	public string ModUUID { get; set; }
	public string ModName { get; set; }

	public override string ToString() => $"[MergeModColumnViewData] ModName({ModName})";
}

/// <summary>
/// One mod's value for a field in the field grid. Changed values are highlighted against Base, clashing ones in red.
/// </summary>
public class MergeFieldCellViewData
{
	public string ModUUID { get; set; }
	public string ModName { get; set; }
	public string Value { get; set; }
	public bool IsChanged { get; set; }
	public bool IsConflict { get; set; }
	public bool IsChosen { get; set; }
	public bool CanPick { get; set; }
	public RxCommandUnit PickCommand { get; set; }

	public override string ToString() => $"[MergeFieldCellViewData] ModName({ModName}) Value({Value})";
}

/// <summary>
/// One item of a list-like field, shown as a chip: kept, added by a mod, or removed by a mod, with a button to remove or restore it.
/// </summary>
public class MergeListItemViewData
{
	public string Value { get; set; }
	public MergeListItemState State { get; set; }
	public string StateText { get; set; }
	public string ToggleText { get; set; }
	public string ToggleToolTip { get; set; }
	public RxCommandUnit ToggleCommand { get; set; }

	public override string ToString() => $"[MergeListItemViewData] Value({Value}) State({State})";
}

/// <summary>
/// A field row in the field grid: Base | each mod | Result.
/// </summary>
public class MergeFieldRowViewData
{
	public MergeFieldResult Field { get; set; }
	public string Name { get; set; }
	public string BaseValue { get; set; }
	public List<MergeFieldCellViewData> Cells { get; set; }
	public string ResultValue { get; set; }
	public string StatusText { get; set; }
	public MergeStatus Status { get; set; }
	public string Explanation { get; set; }
	public bool IsDecided { get; set; }
	public List<MergeListItemViewData> Items { get; set; }

	public override string ToString() => $"[MergeFieldRowViewData] Name({Name}) Status({Status})";

	public MergeFieldRowViewData()
	{
		Cells = new List<MergeFieldCellViewData>();
		Items = new List<MergeListItemViewData>();
	}
}

/// <summary>
/// A file the patch would contain, for "View Output Files".
/// </summary>
public class MergeOutputFileViewData
{
	public string Path { get; set; }
	public string Text { get; set; }

	public override string ToString() => $"[MergeOutputFileViewData] Path({Path})";
}

/// <summary>
/// An entry in the mod filter. An empty UUID shows every mod.
/// </summary>
public class MergeModFilter
{
	public string UUID { get; set; }
	public string Name { get; set; }

	public override string ToString() => $"[MergeModFilter] Name({Name}) UUID({UUID})";
}

/// <summary>
/// The Merge Patch window (Tools > Merge Patch...): the records several mods change, grouped by type, each field's values
/// side by side with the merged result, per-field choices, a preview of the output files, and Build.
/// </summary>
public class MergePatchWindowViewModel : ReactiveObject
{
	private static readonly MergeModFilter _allModsFilter = new MergeModFilter { UUID = "", Name = "All Mods" };

	private readonly MergePatchViewData _data;
	private readonly AlertBar _alert;
	private CancellationTokenSource _cancelToken;

	public MergePatchService Service => _data.Service;

	/// <summary>
	/// The window, as the owner of dialogs.
	/// </summary>
	public Window OwnerWindow { get; set; }

	[Reactive] public bool IsEnabled { get; set; }
	[Reactive] public MergePatchAnalysis Analysis { get; private set; }
	[Reactive] public MergeRecordViewData SelectedRecord { get; set; }
	[Reactive] public MergeFieldRowViewData SelectedField { get; set; }
	[Reactive] public bool ShowNeedsDecisionOnly { get; set; }
	[Reactive] public MergeModFilter SelectedMod { get; set; }
	[Reactive] public MergeOutputFileViewData SelectedOutputFile { get; set; }
	[Reactive] public string CustomValue { get; set; }
	[Reactive] public string RecordExplanation { get; private set; }
	[Reactive] public string SummaryText { get; private set; }
	[Reactive] public string PatchStateText { get; private set; }
	[Reactive] public bool IsBusy { get; private set; }
	[Reactive] public double ProgressValue { get; private set; }
	[Reactive] public string ProgressText { get; private set; }

	[ObservableAsProperty] public Visibility BusyVisibility { get; }
	[ObservableAsProperty] public Visibility FieldDetailsVisibility { get; }
	[ObservableAsProperty] public Visibility ListItemsVisibility { get; }

	public string SafetyText => MergePatchViewData.SafetyText;

	public ObservableCollectionExtended<MergeRecordGroupViewData> Groups { get; } = new ObservableCollectionExtended<MergeRecordGroupViewData>();
	public ObservableCollectionExtended<MergeModColumnViewData> Columns { get; } = new ObservableCollectionExtended<MergeModColumnViewData>();
	public ObservableCollectionExtended<MergeFieldRowViewData> Fields { get; } = new ObservableCollectionExtended<MergeFieldRowViewData>();
	public ObservableCollectionExtended<MergeModFilter> Mods { get; } = new ObservableCollectionExtended<MergeModFilter>();
	public ObservableCollectionExtended<MergeOutputFileViewData> OutputFiles { get; } = new ObservableCollectionExtended<MergeOutputFileViewData>();

	public RxCommandUnit AnalyzeCommand { get; private set; }
	public RxCommandUnit BuildCommand { get; private set; }
	public RxCommandUnit CancelCommand { get; private set; }
	public RxCommandUnit CopyReportCommand { get; private set; }
	public RxCommandUnit PreviewFilesCommand { get; private set; }
	public RxCommandUnit ExportPatchCommand { get; private set; }
	public RxCommandUnit ImportPatchCommand { get; private set; }
	public RxCommandUnit DisableCommand { get; private set; }
	public RxCommandUnit DeleteCommand { get; private set; }
	public RxCommandUnit UseCustomValueCommand { get; private set; }
	public RxCommandUnit ForgetDecisionCommand { get; private set; }

	private string GetModName(string uuid)
	{
		var layer = Analysis?.Results.SelectMany(x => x.Contenders).FirstOrDefault(x => x.ModUUID == uuid);
		if (layer != null && !String.IsNullOrEmpty(layer.ModName))
		{
			return layer.ModName;
		}
		return Analysis?.Inputs.FirstOrDefault(x => x.UUID == uuid)?.Name ?? uuid;
	}

	private void StartProgress(string text)
	{
		_cancelToken?.Dispose();
		_cancelToken = new CancellationTokenSource();
		ProgressValue = 0;
		ProgressText = text;
		IsBusy = true;
	}

	private void ReportProgress(double value, string text)
	{
		RxApp.MainThreadScheduler.Schedule(() =>
		{
			ProgressValue = value;
			if (!String.IsNullOrEmpty(text))
			{
				ProgressText = text;
			}
		});
	}

	private void StopProgress()
	{
		IsBusy = false;
		ProgressText = "";
		_cancelToken?.Dispose();
		_cancelToken = null;
	}

	/// <summary>
	/// Merges the active mods' data in the background and shows the results.
	/// </summary>
	public async Task AnalyzeAsync()
	{
		if (IsBusy)
		{
			return;
		}
		StartProgress("Merging mod data...");
		try
		{
			var order = _data.GetOrderedMods();
			var analysis = await Service.AnalyzeAsync(order, ReportProgress, _cancelToken.Token);
			SetAnalysis(analysis);
			if (!analysis.Success)
			{
				_alert.SetDangerAlert(analysis.Error);
			}
		}
		catch (OperationCanceledException)
		{
			_alert.SetWarningAlert("Cancelled.");
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error merging mod data:\n{ex}");
			_alert.SetDangerAlert($"Error merging mod data: {ex.Message}");
		}
		finally
		{
			StopProgress();
		}
	}

	private void SetAnalysis(MergePatchAnalysis analysis)
	{
		Analysis = analysis;
		var lastUUID = SelectedMod?.UUID;
		var filters = analysis.Results.SelectMany(x => x.Contenders)
			.Where(x => !x.IsBaseGame)
			.GroupBy(x => x.ModUUID)
			.Select(x => new MergeModFilter { UUID = x.Key, Name = String.IsNullOrEmpty(x.First().ModName) ? x.Key : x.First().ModName })
			.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
			.ToList();
		filters.Insert(0, _allModsFilter);
		using (Mods.SuspendNotifications())
		{
			Mods.Clear();
			Mods.AddRange(filters);
		}
		SelectedMod = filters.FirstOrDefault(x => x.UUID == lastUUID) ?? _allModsFilter;
		OutputFiles.Clear();
		UpdateGroups();
	}

	private void UpdateSummary()
	{
		var analysis = Analysis;
		if (analysis == null || !analysis.Success)
		{
			SummaryText = analysis == null ? "Click Refresh to see what the patch would merge." : analysis.Error;
			return;
		}
		if (analysis.Results.Count == 0)
		{
			SummaryText = "No game data is changed by more than one mod, so nothing needs merging.";
			return;
		}
		var needsDecision = analysis.NeedsDecisionCount;
		SummaryText = $"{analysis.Results.Count} record(s) changed by more than one mod: {MergePatchReportFormatter.GetStatusSummary(analysis.Results)}."
			+ (needsDecision > 0 ? " You'll be asked about the ones needing a decision when you build, or pick values here." : "");
	}

	private void UpdateGroups()
	{
		UpdateSummary();
		var analysis = Analysis;
		var selected = SelectedRecord?.Result;
		var expanded = new HashSet<MergeRecordKind>(Groups.Where(x => x.IsExpanded).Select(x => x.Kind));
		var groups = new List<MergeRecordGroupViewData>();
		if (analysis != null)
		{
			var uuid = SelectedMod?.UUID;
			var results = analysis.Results.Where(x => (!ShowNeedsDecisionOnly || x.Status == MergeStatus.NeedsDecision)
				&& (String.IsNullOrEmpty(uuid) || x.Contenders.Any(c => c.ModUUID == uuid)));
			foreach (var kindGroup in results.GroupBy(x => x.Kind).OrderBy(x => x.Key))
			{
				var group = new MergeRecordGroupViewData { Kind = kindGroup.Key, IsExpanded = expanded.Count == 0 || expanded.Contains(kindGroup.Key) };
				group.Records.AddRange(kindGroup.Select(x => new MergeRecordViewData(x)).OrderByDescending(x => x.Status).ThenBy(x => x.Title, StringComparer.OrdinalIgnoreCase));
				group.RefreshHeader();
				groups.Add(group);
			}
		}
		using (Groups.SuspendNotifications())
		{
			Groups.Clear();
			Groups.AddRange(groups);
		}
		SelectedRecord = groups.SelectMany(x => x.Records).FirstOrDefault(x => x.Result == selected);
		UpdateFields();
	}

	private void UpdateFields()
	{
		var record = SelectedRecord?.Result;
		var selectedName = SelectedField?.Name;
		var columns = new List<MergeModColumnViewData>();
		var rows = new List<MergeFieldRowViewData>();
		if (record != null)
		{
			columns.AddRange(record.Contenders.Select(x => new MergeModColumnViewData { ModUUID = x.ModUUID, ModName = String.IsNullOrEmpty(x.ModName) ? GetModName(x.ModUUID) : x.ModName }));
			foreach (var field in record.Fields)
			{
				rows.Add(CreateRow(record, field, columns));
			}
			RecordExplanation = record.Explanation ?? "";
		}
		else
		{
			RecordExplanation = "";
		}
		using (Columns.SuspendNotifications())
		{
			Columns.Clear();
			Columns.AddRange(columns);
		}
		using (Fields.SuspendNotifications())
		{
			Fields.Clear();
			Fields.AddRange(rows);
		}
		SelectedField = rows.FirstOrDefault(x => x.Name == selectedName) ?? rows.FirstOrDefault(x => x.Status == MergeStatus.NeedsDecision);
	}

	private MergeFieldRowViewData CreateRow(MergeRecordResult record, MergeFieldResult field, List<MergeModColumnViewData> columns)
	{
		var canPick = field.Status == MergeStatus.NeedsDecision || field.Status == MergeStatus.UserResolved || field.Status == MergeStatus.DefaultedToLaterMod;
		var row = new MergeFieldRowViewData
		{
			Field = field,
			Name = field.Name,
			BaseValue = MergePatchReportFormatter.FormatValue(field.BaseValue),
			ResultValue = field.Status == MergeStatus.NeedsDecision ? $"(undecided; {MergePatchReportFormatter.FormatValue(field.MergedValue)} for now)" : MergePatchReportFormatter.FormatValue(field.MergedValue),
			Status = field.Status,
			StatusText = $"{MergePatchReportFormatter.GetStatusSymbol(field.Status)} {MergePatchReportFormatter.GetStatusLabel(field.Status)}".Trim(),
			Explanation = field.Explanation ?? "",
			IsDecided = Service.FindDecision(record.Id, field.Name) != null
		};
		foreach (var column in columns)
		{
			var hasValue = field.ModValues.Any(x => x.Key == column.ModUUID);
			var value = MergeClashResolver.GetModValue(field, column.ModUUID);
			var isChanged = hasValue && value != field.BaseValue;
			var uuid = column.ModUUID;
			var cell = new MergeFieldCellViewData
			{
				ModUUID = uuid,
				ModName = column.ModName,
				Value = hasValue ? MergePatchReportFormatter.FormatValue(value) : "",
				IsChanged = isChanged,
				IsConflict = isChanged && field.Status == MergeStatus.NeedsDecision,
				IsChosen = field.ChosenModUUID == uuid,
				CanPick = canPick && hasValue
			};
			cell.PickCommand = ReactiveCommand.Create(() => Decide(record, field.Name, uuid, null));
			row.Cells.Add(cell);
		}
		foreach (var item in field.Items)
		{
			var names = MergePatchReportFormatter.JoinNames(item.ModUUIDs.Select(GetModName).ToList());
			var itemValue = item.Value;
			var state = item.State;
			var chip = new MergeListItemViewData
			{
				Value = item.Value,
				State = item.State,
				StateText = state switch
				{
					MergeListItemState.Added => $"added by {names}",
					MergeListItemState.Removed => $"removed by {names}",
					_ => "kept"
				},
				ToggleText = state == MergeListItemState.Removed ? "+" : "✕",
				ToggleToolTip = state == MergeListItemState.Removed ? "Put this item back in the merged list" : "Leave this item out of the merged list"
			};
			chip.ToggleCommand = ReactiveCommand.Create(() => ToggleListItem(record, field, itemValue, state != MergeListItemState.Removed));
			row.Items.Add(chip);
		}
		return row;
	}

	private void Decide(MergeRecordResult record, string fieldName, string modUUID, string customValue)
	{
		try
		{
			Service.Decide(record, fieldName, modUUID, customValue);
			SelectedRecord?.Refresh();
			UpdateGroups();
			_alert.SetSuccessAlert($"Saved your choice for {fieldName}. Build the patch to apply it.");
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error saving a merge decision:\n{ex}");
			_alert.SetDangerAlert($"Error saving the choice: {ex.Message}");
		}
	}

	/// <summary>
	/// Removes an item from (or restores it to) the merged list, saved as a custom value for the field.
	/// </summary>
	private void ToggleListItem(MergeRecordResult record, MergeFieldResult field, string value, bool remove)
	{
		var items = field.Items.Where(x => x.State != MergeListItemState.Removed).Select(x => x.Value).ToList();
		if (remove)
		{
			items.Remove(value);
		}
		else if (!items.Contains(value))
		{
			items.Add(value);
		}
		Decide(record, field.Name, "", MergeTextUtils.JoinList(items));
	}

	private async Task BuildAsync()
	{
		if (IsBusy)
		{
			return;
		}
		var state = Service.State;
		if (state == MergePatchState.Imported || state == MergePatchState.ImportedMismatch)
		{
			var answer = Xceed.Wpf.Toolkit.MessageBox.Show(OwnerWindow, "The installed merge patch was imported from another player. Replace it with one built from your mods?\n\nIn multiplayer, every player needs the same patch.",
				"Replace Imported Patch", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
			if (answer != MessageBoxResult.Yes)
			{
				return;
			}
		}
		StartProgress("Building the merge patch...");
		try
		{
			var result = await _data.BuildAsync(OwnerWindow, ReportProgress, _cancelToken.Token, null, true);
			if (result.Analysis != null)
			{
				SetAnalysis(result.Analysis);
			}
			if (result.Success)
			{
				_alert.SetSuccessAlert(result.Message);
				OutputFiles.Clear();
			}
			else if (result.Cancelled)
			{
				_alert.SetWarningAlert(result.Message);
			}
			else
			{
				_alert.SetDangerAlert(result.Message);
			}
		}
		finally
		{
			StopProgress();
		}
	}

	private void PreviewFiles()
	{
		if (Analysis == null || !Analysis.Success)
		{
			_alert.SetWarningAlert("Click Refresh first.");
			return;
		}
		try
		{
			var files = Service.PreviewFiles(Analysis);
			var entries = files.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new MergeOutputFileViewData { Path = x.Key, Text = x.Value }).ToList();
			using (OutputFiles.SuspendNotifications())
			{
				OutputFiles.Clear();
				OutputFiles.AddRange(entries);
			}
			SelectedOutputFile = entries.FirstOrDefault(x => !x.Path.EndsWith("meta.lsx") && !x.Path.EndsWith(".json")) ?? entries.FirstOrDefault();
			_alert.SetInformationAlert($"The patch would contain {entries.Count} file(s).");
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error previewing the merge patch files:\n{ex}");
			_alert.SetDangerAlert($"Error previewing the patch files: {ex.Message}");
		}
	}

	private void UpdatePatchStateText()
	{
		var manifest = Service.InstalledManifest;
		var version = manifest != null ? $" (v{MergePatchLayout.FormatVersion(manifest.Version64)})" : "";
		var details = Service.StateDetails;
		PatchStateText = Service.State switch
		{
			MergePatchState.Disabled => "The merge patch is turned off. Turn on 'Merge Patch (Experimental)' in the preferences to use it.",
			MergePatchState.Unknown => "Checking the merge patch...",
			MergePatchState.NotBuilt => "There's no merge patch yet. Review what would be merged, then click Build Patch.",
			MergePatchState.Inactive => $"The merge patch{version} is installed but not in the active load order.",
			MergePatchState.UpToDate => $"The merge patch{version} is up to date.",
			MergePatchState.Stale => $"The merge patch{version} is out of date. {details}".Trim(),
			MergePatchState.Imported => $"This merge patch{version} was imported from another player and matches your mods.",
			MergePatchState.ImportedMismatch => $"This merge patch{version} was imported from another player and doesn't match your mods:\n{details}",
			_ => ""
		};
	}

	public MergePatchWindowViewModel(MergePatchViewData data, AlertBar alert)
	{
		_data = data;
		_alert = alert;
		IsEnabled = true;
		SelectedMod = _allModsFilter;
		Mods.Add(_allModsFilter);
		CustomValue = "";
		SummaryText = "Click Refresh to see what the patch would merge.";
		RecordExplanation = "";
		PatchStateText = "";
		ProgressText = "";

		this.WhenAnyValue(x => x.IsBusy).Select(b => b ? Visibility.Visible : Visibility.Collapsed).ToUIProperty(this, x => x.BusyVisibility, Visibility.Collapsed);
		this.WhenAnyValue(x => x.SelectedField).Select(x => x != null ? Visibility.Visible : Visibility.Collapsed).ToUIProperty(this, x => x.FieldDetailsVisibility, Visibility.Collapsed);
		this.WhenAnyValue(x => x.SelectedField).Select(x => x != null && x.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed).ToUIProperty(this, x => x.ListItemsVisibility, Visibility.Collapsed);

		this.WhenAnyValue(x => x.SelectedRecord).Skip(1).ObserveOn(RxApp.MainThreadScheduler).Subscribe(_ => UpdateFields());
		this.WhenAnyValue(x => x.ShowNeedsDecisionOnly, x => x.SelectedMod).Skip(1).Throttle(TimeSpan.FromMilliseconds(50)).ObserveOn(RxApp.MainThreadScheduler).Subscribe(_ => UpdateGroups());
		this.WhenAnyValue(x => x.SelectedField).Subscribe(x => CustomValue = x?.Field.MergedValue ?? "");
		Service.WhenAnyValue(x => x.State, x => x.StateDetails, x => x.InstalledManifest).ObserveOn(RxApp.MainThreadScheduler).Subscribe(_ => UpdatePatchStateText());

		var notBusy = this.WhenAnyValue(x => x.IsBusy, b => !b);
		var canMerge = this.WhenAnyValue(x => x.IsBusy, x => x.IsEnabled, (busy, enabled) => !busy && enabled);
		var hasAnalysis = this.WhenAnyValue(x => x.IsBusy, x => x.Analysis, (busy, analysis) => !busy && analysis != null && analysis.Success);
		var hasPatch = this.WhenAnyValue(x => x.IsBusy, x => x.Service.PatchMod, (busy, mod) => !busy && mod != null);

		AnalyzeCommand = ReactiveCommand.CreateFromTask(AnalyzeAsync, canMerge);
		BuildCommand = ReactiveCommand.CreateFromTask(BuildAsync, canMerge);
		CancelCommand = ReactiveCommand.Create(() => _cancelToken?.Cancel(), this.WhenAnyValue(x => x.IsBusy));
		CopyReportCommand = ReactiveCommand.Create(() =>
		{
			var results = Groups.SelectMany(x => x.Records).Select(x => x.Result).ToList();
			Clipboard.SetText(MergePatchReportFormatter.GetReportText(results, GetModName));
			_alert.SetSuccessAlert($"Copied the report for {results.Count} record(s) to the clipboard.");
		}, hasAnalysis);
		PreviewFilesCommand = ReactiveCommand.Create(PreviewFiles, hasAnalysis);
		ExportPatchCommand = ReactiveCommand.Create(() =>
		{
			if (_data.ExportPatch(OwnerWindow, out var message))
			{
				_alert.SetSuccessAlert(message);
			}
			else if (!String.IsNullOrEmpty(message))
			{
				_alert.SetDangerAlert(message);
			}
		}, hasPatch);
		ImportPatchCommand = ReactiveCommand.CreateFromTask(async () =>
		{
			var message = await _data.ImportPatchAsync(OwnerWindow);
			if (!String.IsNullOrEmpty(message))
			{
				_alert.SetInformationAlert(message);
			}
		}, notBusy);
		DisableCommand = ReactiveCommand.Create(() =>
		{
			_data.DisablePatch();
			_alert.SetInformationAlert($"Disabled the merge patch. {MergePatchViewData.SaveWarningText}");
		}, this.WhenAnyValue(x => x.IsBusy, x => x.Service.PatchMod.IsActive, (busy, active) => !busy && active));
		DeleteCommand = ReactiveCommand.Create(() =>
		{
			if (_data.DeletePatch(OwnerWindow, out var message))
			{
				_alert.SetSuccessAlert(message);
			}
			else if (!String.IsNullOrEmpty(message))
			{
				_alert.SetDangerAlert(message);
			}
		}, hasPatch);

		var hasRecordField = this.WhenAnyValue(x => x.IsBusy, x => x.SelectedField, (busy, field) => !busy && field != null);
		UseCustomValueCommand = ReactiveCommand.Create(() => Decide(SelectedRecord.Result, SelectedField.Name, "", CustomValue ?? ""), hasRecordField);
		ForgetDecisionCommand = ReactiveCommand.Create(() =>
		{
			Service.RemoveDecision(SelectedRecord.Result, SelectedField.Name);
			SelectedRecord.Refresh();
			UpdateGroups();
			_alert.SetInformationAlert("Forgot your choice for this field.");
		}, this.WhenAnyValue(x => x.IsBusy, x => x.SelectedField, (busy, field) => !busy && field != null && field.IsDecided));
	}
}
