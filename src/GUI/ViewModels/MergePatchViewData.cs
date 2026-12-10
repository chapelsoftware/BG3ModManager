using DivinityModManager.AppServices;
using DivinityModManager.Models;
using DivinityModManager.Models.Merging;
using DivinityModManager.Util;
using DivinityModManager.Util.Merging;
using DivinityModManager.Views;

using Microsoft.Win32;

using System.Windows;

namespace DivinityModManager.ViewModels;

/// <summary>
/// Connects MergePatchService to the main window: the out-of-date banner, keeping the patch at the end of the active list,
/// rebuilding before export, the step-through clash dialog, and adding the built or imported patch to the mod list.
/// </summary>
public class MergePatchViewData : ReactiveObject
{
	private readonly MainWindowViewModel _vm;

	public MergePatchService Service { get; private set; }

	[ObservableAsProperty] public Visibility BannerVisibility { get; }
	[ObservableAsProperty] public string BannerText { get; }
	[ObservableAsProperty] public string BannerToolTip { get; }

	public RxCommandUnit RebuildCommand { get; private set; }
	public RxCommandUnit DisableCommand { get; private set; }

	public const string SafetyText = "Your mods are never modified. The patch is a separate mod you can disable or delete at any time. If you play multiplayer, every player needs the same patch file (Export Patch...).";
	public const string SaveWarningText = "Disabling or changing the patch mid-playthrough has the same risks as removing or updating any mod.";

	/// <summary>
	/// The effective load order the game gets (DivinityModDataLoader.BuildOutputList), including the patch if it's active.
	/// </summary>
	public List<DivinityModData> GetOrderedMods()
	{
		if (_vm.SelectedModOrder == null)
		{
			return new List<DivinityModData>();
		}
		return DivinityModDataLoader.BuildOutputList(_vm.SelectedModOrder.Order, _vm.Mods, _vm.Settings.AutoAddDependenciesWhenExporting, _vm.SelectedAdventureMod);
	}

	/// <summary>
	/// Checks whether the patch is out of date (cheap: file sizes and times only). Call from the main thread.
	/// </summary>
	public void CheckState()
	{
		if (_vm.IsInitialized && !_vm.IsRefreshing)
		{
			Service.CheckState(GetOrderedMods());
		}
	}

	/// <summary>
	/// Marks the patch and Compatibility Framework mods after the mods are (re)loaded. Call from the main thread.
	/// </summary>
	public void OnModsLoaded()
	{
		Service.UpdateModFlags(_vm.Mods);
		PinPatchInActiveList();
		CheckState();
	}

	/// <summary>
	/// Moves the patch row (and Compatibility Framework after it) to the end of the active list, where BuildOutputList puts them.
	/// </summary>
	public void PinPatchInActiveList()
	{
		var active = _vm.ActiveMods;
		if (MergePatchOrder.IsPinned(active, x => x.IsMergePatch, x => x.IsCompatibilityFramework))
		{
			return;
		}
		var pinned = MergePatchOrder.PinPatch(active, x => x.IsMergePatch, x => x.IsCompatibilityFramework);
		for (var i = 0; i < pinned.Count; i++)
		{
			var oldIndex = active.IndexOf(pinned[i]);
			if (oldIndex != i)
			{
				active.Move(oldIndex, i);
			}
		}
		for (var i = 0; i < active.Count; i++)
		{
			active[i].Index = i;
		}
	}

	private string GetModName(string uuid)
	{
		var mod = _vm.Mods.FirstOrDefault(x => x.UUID == uuid);
		return mod?.DisplayName ?? uuid;
	}

	/// <summary>
	/// Shows the step-through dialog for the clashes, one at a time, on the main thread.
	/// </summary>
	public async Task<MergeClashResolution> ResolveClashesAsync(IReadOnlyList<MergeClash> clashes, Window owner)
	{
		return await Observable.Start(() =>
		{
			var window = new MergeClashWindow();
			AdonisUI.ResourceLocator.SetColorScheme(window.Resources, !_vm.Settings.DarkThemeEnabled ? DivinityApp.LightTheme : DivinityApp.DarkTheme);
			window.ViewModel.Load(clashes, GetModName);
			if (owner != null && owner.IsVisible)
			{
				window.Owner = owner;
			}
			window.ShowDialog();
			return window.ViewModel.Resolution;
		}, RxApp.MainThreadScheduler);
	}

	/// <summary>
	/// Builds the patch (asking about clashes first), then puts the new patch in the mod list.
	/// </summary>
	/// <param name="owner">The window the step-through dialog belongs to.</param>
	/// <param name="analysis">Results already reviewed in the Merge Patch window. Optional.</param>
	/// <param name="activate">Put the patch in the active load order even if it was inactive (an explicit Build from the Merge Patch window).</param>
	public async Task<MergePatchBuildResult> BuildAsync(Window owner, Action<double, string> progress, CancellationToken token, MergePatchAnalysis analysis = null, bool activate = false)
	{
		var order = await Observable.Start(GetOrderedMods, RxApp.MainThreadScheduler);
		var result = await Service.BuildAsync(order, x => ResolveClashesAsync(x, owner), progress, token, analysis);
		if (result.Success)
		{
			var error = await AddPatchToModListAsync(activate, token);
			if (!String.IsNullOrEmpty(error))
			{
				result.Success = false;
				result.Message = $"{result.Message} {error}";
			}
		}
		return result;
	}

	/// <summary>
	/// Loads the patch pak and puts it in the mod list, replacing the previous patch. A new patch is activated;
	/// a rebuilt one stays active or inactive as it was.
	/// </summary>
	/// <returns>Why the patch couldn't be added, for the user. Empty if it was added.</returns>
	public async Task<string> AddPatchToModListAsync(bool activate, CancellationToken token)
	{
		try
		{
			var mod = await Service.LoadPatchModAsync(token);
			await Observable.Start(() =>
			{
				var oldMod = Service.PatchMod;
				var toActiveList = activate || oldMod == null || oldMod.IsActive;
				if (oldMod != null && oldMod.UUID != mod?.UUID)
				{
					_vm.RemoveDeletedMods(new HashSet<string> { oldMod.UUID });
				}
				if (mod != null)
				{
					_vm.AddMergePatchMod(mod, toActiveList);
				}
				Service.SetPatchMod(mod);
				PinPatchInActiveList();
				_vm.UpdateOrderFromActiveMods();
				CheckState();
			}, RxApp.MainThreadScheduler);
			return "";
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error adding the merge patch to the mod list:\n{ex}");
			return $"Error adding the merge patch to the mod list (refresh to load it): {ex.Message}";
		}
	}

	/// <summary>
	/// Called when exporting the load order to the game. If the active patch is out of date, it's rebuilt first (asking about
	/// new clashes). Returns false if the export should stop.
	/// </summary>
	public async Task<bool> PrepareForExportAsync()
	{
		if (!_vm.Settings.EnableMergePatch)
		{
			return true;
		}
		var order = await Observable.Start(GetOrderedMods, RxApp.MainThreadScheduler);
		if (!order.Any(x => x.IsMergePatch))
		{
			return true;
		}
		var state = await Observable.Start(() => Service.GetState(order, out _, out _), RxApp.TaskpoolScheduler);
		if (state == MergePatchState.ImportedMismatch)
		{
			await Observable.Start(() => _vm.ShowAlert("The imported merge patch doesn't match your mods. Every player needs the same mods and patch (Tools > Merge Patch).", AlertType.Warning, 60), RxApp.MainThreadScheduler);
			return true;
		}
		if (state != MergePatchState.Stale)
		{
			return true;
		}
		if (!_vm.Settings.MergePatchAutoRebuild)
		{
			await Observable.Start(() => _vm.ShowAlert("The merge patch is out of date. Rebuild it with Tools > Merge Patch.", AlertType.Warning, 60), RxApp.MainThreadScheduler);
			return true;
		}

		var token = await Observable.Start(() =>
		{
			_vm.MainProgressTitle = "Rebuilding the merge patch...";
			_vm.MainProgressWorkText = "";
			_vm.MainProgressValue = 0d;
			_vm.MainProgressToken = new CancellationTokenSource();
			_vm.CanCancelProgress = true;
			_vm.MainProgressIsActive = true;
			return _vm.MainProgressToken.Token;
		}, RxApp.MainThreadScheduler);

		MergePatchBuildResult result;
		try
		{
			result = await BuildAsync(_vm.Window, (value, text) => RxApp.MainThreadScheduler.Schedule(() =>
			{
				_vm.MainProgressValue = value;
				if (!String.IsNullOrEmpty(text))
				{
					_vm.MainProgressWorkText = text;
				}
			}), token);
		}
		finally
		{
			await Observable.Start(() =>
			{
				_vm.MainProgressIsActive = false;
				_vm.MainProgressToken?.Dispose();
				_vm.MainProgressToken = null;
			}, RxApp.MainThreadScheduler);
		}

		await Observable.Start(() =>
		{
			if (result.Success)
			{
				_vm.ShowAlert(result.Message, AlertType.Success, 20);
			}
			else if (result.Cancelled)
			{
				_vm.ShowAlert($"Export cancelled: the merge patch is out of date. {result.Message} Disable the patch to export without it.", AlertType.Warning, 60);
			}
			else
			{
				_vm.ShowAlert($"Export cancelled: {result.Message}", AlertType.Danger, 60);
			}
		}, RxApp.MainThreadScheduler);
		return result.Success;
	}

	/// <summary>
	/// Takes the patch out of the active load order. The pak stays in the Mods folder.
	/// </summary>
	public void DisablePatch()
	{
		var mod = Service.PatchMod;
		if (mod != null && mod.IsActive)
		{
			_vm.RemoveActiveMod(mod);
			_vm.ShowAlert($"Disabled the merge patch. Export the load order to apply it. {SaveWarningText}", AlertType.Info, 30);
		}
		CheckState();
	}

	/// <summary>
	/// Removes the patch pak (kept as a .bak) and takes it out of the mod list, after asking.
	/// </summary>
	public bool DeletePatch(Window owner, out string message)
	{
		message = "";
		var result = Xceed.Wpf.Toolkit.MessageBox.Show(owner, $"Delete the merge patch?\n\nThe previous file is kept as a .bak backup. {SaveWarningText}", "Delete Merge Patch",
			MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No, _vm.Window.MessageBoxStyle);
		if (result != MessageBoxResult.Yes)
		{
			return false;
		}
		var mod = Service.PatchMod;
		var success = Service.DeletePatch(out message);
		if (success)
		{
			if (mod != null)
			{
				_vm.RemoveDeletedMods(new HashSet<string> { mod.UUID });
			}
			Service.SetPatchMod(null);
			CheckState();
		}
		return success;
	}

	/// <summary>
	/// Saves the patch and its manifest as a .zip for the other players.
	/// </summary>
	public bool ExportPatch(Window owner, out string message)
	{
		message = "";
		var manifest = Service.InstalledManifest;
		var version = manifest != null ? "_v" + MergePatchLayout.FormatVersion(manifest.Version64) : "";
		var dialog = new SaveFileDialog
		{
			AddExtension = true,
			DefaultExt = ".zip",
			Filter = "Archive file (*.zip)|*.zip",
			FileName = $"BG3MM_MergedPatch{version}.zip",
			Title = "Export Merge Patch..."
		};
		if (dialog.ShowDialog(owner) != true)
		{
			return false;
		}
		return Service.ExportPatch(dialog.FileName, out message);
	}

	/// <summary>
	/// Installs a patch another player exported, after checking it matches the local mods (and asking if it doesn't).
	/// </summary>
	public async Task<string> ImportPatchAsync(Window owner)
	{
		var dialog = new OpenFileDialog
		{
			CheckFileExists = true,
			CheckPathExists = true,
			Filter = "Merge patch (*.zip;*.pak)|*.zip;*.pak|All files (*.*)|*.*",
			Title = "Import Merge Patch...",
			Multiselect = false
		};
		if (dialog.ShowDialog(owner) != true)
		{
			return "";
		}
		var order = GetOrderedMods();
		var filePath = dialog.FileName;
		var check = await Observable.Start(() => Service.CheckImport(filePath, order), RxApp.TaskpoolScheduler);
		string message;
		try
		{
			if (!check.CanImport)
			{
				return check.Error;
			}
			if (!check.Comparison.IsMatch)
			{
				var lines = MergePatchManifestMatcher.GetSummaryLines(check.Comparison);
				var shown = String.Join("\n", lines.Take(15)) + (lines.Count > 15 ? $"\n...and {lines.Count - 15} more" : "");
				var answer = Xceed.Wpf.Toolkit.MessageBox.Show(owner, $"This patch was built with different mods than yours:\n\n{shown}\n\nEvery player needs the same mods, in the same order, for the patch to work. Install it anyway?",
					"Merge Patch Doesn't Match", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No, _vm.Window.MessageBoxStyle);
				if (answer != MessageBoxResult.Yes)
				{
					return "";
				}
			}
			if (!Service.InstallImportedPatch(check, out message))
			{
				return message;
			}
		}
		finally
		{
			MergePatchService.DeleteTempCopy(check);
		}
		var error = await AddPatchToModListAsync(true, CancellationToken.None);
		return String.IsNullOrEmpty(error) ? message : $"{message} {error}";
	}

	private static string GetBannerText(MergePatchState state, bool isBusy)
	{
		if (isBusy)
		{
			return "Building the merge patch...";
		}
		return state switch
		{
			MergePatchState.Stale => "Merge patch is out of date.",
			MergePatchState.ImportedMismatch => "The imported merge patch doesn't match your mods.",
			_ => ""
		};
	}

	public MergePatchViewData(MainWindowViewModel vm)
	{
		_vm = vm;
		Service = new MergePatchService
		{
			Settings = vm.Settings,
			Pathways = vm.PathwayData,
			SaveSettings = vm.SaveSettings
		};
		vm.WhenAnyValue(x => x.Version).WhereNotNull().Subscribe(x => Service.GeneratorVersion = x.ToString());

		Observable.Start(() =>
		{
			Service.LoadRules();
			Service.LoadDecisions();
		}, RxApp.TaskpoolScheduler).Subscribe(_ => { }, ex => DivinityApp.Log($"Error loading merge patch data:\n{ex}"));

		var whenState = Service.WhenAnyValue(x => x.State, x => x.IsBusy, x => x.StateDetails);
		whenState.Select(x => vm.Settings.EnableMergePatch && (x.Item1 == MergePatchState.Stale || x.Item1 == MergePatchState.ImportedMismatch || x.Item2) ? Visibility.Visible : Visibility.Collapsed)
			.ToUIProperty(this, x => x.BannerVisibility, Visibility.Collapsed);
		whenState.Select(x => GetBannerText(x.Item1, x.Item2)).ToUIProperty(this, x => x.BannerText, "");
		whenState.Select(x => String.IsNullOrEmpty(x.Item3) ? null : x.Item3).ToUIProperty(this, x => x.BannerToolTip);

		var canRebuild = Service.WhenAnyValue(x => x.IsBusy, x => x.State, (busy, state) => !busy && state == MergePatchState.Stale);
		RebuildCommand = ReactiveCommand.CreateFromTask(async () =>
		{
			var result = await BuildAsync(vm.Window, null, CancellationToken.None);
			vm.ShowAlert(result.Message, result.Success ? AlertType.Success : (result.Cancelled ? AlertType.Warning : AlertType.Danger), 30);
		}, canRebuild);
		DisableCommand = ReactiveCommand.Create(DisablePatch, Service.WhenAnyValue(x => x.IsBusy, b => !b));

		vm.Settings.WhenAnyValue(x => x.EnableMergePatch).Skip(1).ObserveOn(RxApp.MainThreadScheduler).Subscribe(_ => OnModsLoaded());
		Service.WhenAnyValue(x => x.DecisionsVersion).Skip(1).Throttle(TimeSpan.FromMilliseconds(250)).ObserveOn(RxApp.MainThreadScheduler).Subscribe(_ => CheckState());
	}
}
