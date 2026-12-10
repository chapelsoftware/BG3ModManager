using DivinityModManager.Extensions;
using DivinityModManager.Models;
using DivinityModManager.Models.Merging;
using DivinityModManager.Util;
using DivinityModManager.Util.Merging;
using DivinityModManager.Util.Merging.Pak;

using Newtonsoft.Json;

using System.IO.Compression;

namespace DivinityModManager.AppServices;

/// <summary>
/// Owns the generated merge patch: its identity, whether it's out of date, merging the active mods' data (Analyze),
/// writing the patch pak (Build), the user's saved decisions, and sharing the patch with other players (Export/Import).
/// <para>Merging runs in the background with cancellation and progress. The patch is only ever rebuilt when the user asks
/// (Build) or when exporting the load order, never in the middle of a play session.</para>
/// </summary>
public class MergePatchService : ReactiveObject
{
	public const string DecisionsFileName = "MergeDecisions.json";

	/// <summary>
	/// The only localization language the patch merges.
	/// </summary>
	public const string Language = "English";

		private MergeDecisionStore _decisions = new MergeDecisionStore();
	private readonly object _decisionsLock = new object();
	private readonly SemaphoreSlim _buildLock = new SemaphoreSlim(1, 1);
	private readonly object _manifestLock = new object();
	private MergeInputFingerprint _cachedManifestPak;
	private MergePatchManifest _cachedManifest;
	private MergePatchBuildInfo _cachedBuildInfo;
	private int _lastCheckId = 0;

	public DivinityModManagerSettings Settings { get; set; }
	public DivinityPathwayData Pathways { get; set; }

	/// <summary>
	/// Reads the records, merges them and builds the patch files. Created from Resources/MergeRules.json by LoadRules.
	/// </summary>
	public MergePatchPipeline Pipeline { get; private set; }

	/// <summary>
	/// MergeRulesLoader.ComputeHash of the rules, part of the staleness fingerprint.
	/// </summary>
	public string RulesVersion { get; private set; }

	public IMergePatchWriter Writer { get; set; }

	/// <summary>
	/// The app version, recorded in the manifest and part of the staleness fingerprint.
	/// </summary>
	public string GeneratorVersion { get; set; }

	/// <summary>
	/// Saves the settings after the patch UUID is created.
	/// </summary>
	public Func<bool> SaveSettings { get; set; }

	/// <summary>
	/// The result of the latest staleness check. Set on the main thread.
	/// </summary>
	[Reactive] public MergePatchState State { get; private set; }

	/// <summary>
	/// Why the patch is out of date or doesn't match, one reason per line. Set on the main thread.
	/// </summary>
	[Reactive] public string StateDetails { get; private set; }

	/// <summary>
	/// The patch in the mod list, if it's installed.
	/// </summary>
	[Reactive] public DivinityModData PatchMod { get; private set; }

	/// <summary>
	/// The manifest of the installed patch, if it could be read.
	/// </summary>
	[Reactive] public MergePatchManifest InstalledManifest { get; private set; }

	[Reactive] public bool IsBusy { get; private set; }

	/// <summary>
	/// Incremented whenever the saved decisions change.
	/// </summary>
	[Reactive] public int DecisionsVersion { get; private set; }

	/// <summary>
	/// Where the patch is written: Mods/BG3MM_MergedPatch.pak.
	/// </summary>
	public string PatchPath => Path.Join(Pathways?.AppDataModsPath ?? "", MergePatchLayout.PakFileName);

	public string DecisionsFilePath => DivinityApp.GetAppDirectory("Data", DecisionsFileName);

	public MergeRules Rules => Pipeline.Engine.Rules;

	/// <summary>
	/// Loads the merge rules from Resources/MergeRules.json (the defaults if it's missing or invalid).
	/// </summary>
	public void LoadRules()
	{
		var path = DivinityApp.GetAppDirectory(DivinityApp.PATH_RESOURCES, DivinityApp.PATH_MERGE_RULES);
		MergeRules rules;
		try
		{
			rules = MergeRulesLoader.Load(path);
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error loading merge rules from '{path}':\n{ex}");
			rules = MergeRulesLoader.CreateDefault();
		}
		Pipeline = new MergePatchPipeline(rules);
		RulesVersion = MergeRulesLoader.ComputeHash(rules);
	}

	#region Mod Recognition
	/// <summary>
	/// The patch is recognised by its manifest, so a patch imported from another player (with their UUID) is recognised too.
	/// </summary>
	public static bool IsMergePatchMod(DivinityModData mod)
	{
		return mod.Files != null && !String.IsNullOrEmpty(mod.Folder) && mod.Files.Contains(MergePatchLayout.GetManifestPath(mod.Folder));
	}

	/// <summary>
	/// True if the mod has a cooperative config (MergeRules.CooperativeConfigPaths, e.g. Mods/*/ScriptExtender/CompatibilityFrameworkConfig.json)
	/// in its own folder.
	/// </summary>
	public bool UsesCompatibilityFrameworkConfig(DivinityModData mod)
	{
		if (mod.Files == null || String.IsNullOrEmpty(mod.Folder))
		{
			return false;
		}
		return Rules.CooperativeConfigPaths.Any(x => mod.Files.Contains(x.Replace("*", mod.Folder)));
	}

	/// <summary>
	/// True for Compatibility Framework itself: a cooperative mod in MergeRules that loads after the patch, or a mod with its folder or name.
	/// </summary>
	public bool IsCompatibilityFrameworkMod(DivinityModData mod)
	{
		if (Rules.CooperativeMods.Any(x => x.LoadAfterPatch && !String.IsNullOrEmpty(x.UUID) && String.Equals(x.UUID, mod.UUID, StringComparison.OrdinalIgnoreCase)))
		{
			return true;
		}
		return "CompatibilityFramework".Equals(mod.Folder, StringComparison.OrdinalIgnoreCase)
			|| "Compatibility Framework".Equals(mod.Name, StringComparison.OrdinalIgnoreCase);
	}

	public void ApplyModFlags(DivinityModData mod)
	{
		mod.IsMergePatch = IsMergePatchMod(mod);
		mod.IsCompatibilityFramework = IsCompatibilityFrameworkMod(mod);
		mod.UsesCompatibilityFramework = Settings?.EnableMergePatch == true && !mod.IsCompatibilityFramework && UsesCompatibilityFrameworkConfig(mod);
	}

	/// <summary>
	/// Marks the merge patch and Compatibility Framework mods, and finds the installed patch. Call from the main thread after loading mods.
	/// </summary>
	public void UpdateModFlags(IEnumerable<DivinityModData> mods)
	{
		DivinityModData patchMod = null;
		foreach (var mod in mods)
		{
			ApplyModFlags(mod);
			if (mod.IsMergePatch && (patchMod == null || IsPatchPath(mod.FilePath)))
			{
				patchMod = mod;
			}
		}
		PatchMod = patchMod;
	}

	private bool IsPatchPath(string path)
	{
		return !String.IsNullOrEmpty(path) && String.Equals(Path.GetFullPath(path), Path.GetFullPath(PatchPath), StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// The mods the patch is built from: the effective load order as it will be once the patch is pinned (MergePatchOrder.GetInputOrder),
	/// without the patch and without the base game modules (those are read as base game data).
	/// </summary>
	public static List<DivinityModData> GetInputMods(IEnumerable<DivinityModData> orderedMods)
	{
		return MergePatchOrder.GetInputOrder(orderedMods.Where(x => !x.IsLarianMod), x => x.IsMergePatch, x => x.IsCompatibilityFramework);
	}

	public static MergePatchSourceMod ToSourceMod(DivinityModData mod)
	{
		var input = new MergePatchSourceMod
		{
			UUID = mod.UUID,
			Name = mod.DisplayName ?? mod.Name ?? "",
			Folder = mod.Folder ?? "",
			Version64 = (long)(mod.Version?.VersionInt ?? 0)
		};
		// Editor projects are loose files with no pak, so the merge can't read them
		if (!mod.IsEditorMod && !String.IsNullOrEmpty(mod.FilePath) && mod.FilePath.EndsWith(".pak", StringComparison.OrdinalIgnoreCase) && File.Exists(mod.FilePath))
		{
			input.PakPath = mod.FilePath;
			input.PakFingerprints = MergeFingerprintHelper.GetModPakFingerprints(mod.FilePath, false);
			input.HasMergeData = mod.Files != null && mod.Files.Any(x => MergePakFileReader.IsMergeDataPath(x, Language));
		}
		return input;
	}

	/// <summary>
	/// The manifest entry for a mod.
	/// </summary>
	public static MergePatchInput ToManifestInput(MergePatchSourceMod mod)
	{
		return new MergePatchInput
		{
			ModUUID = mod.UUID,
			ModName = mod.Name,
			Version64 = mod.Version64,
			Fingerprint = MergePatchFingerprint.GetPakFingerprint(mod.PakFingerprints)
		};
	}
	#endregion

	#region Identity
	/// <summary>
	/// The patch UUID, creating (and saving) it the first time. Call from the main thread.
	/// </summary>
	public string GetPatchUUID()
	{
		if (String.IsNullOrEmpty(Settings.MergePatchUUID))
		{
			Settings.MergePatchUUID = Guid.NewGuid().ToString();
			SaveSettings?.Invoke();
		}
		return Settings.MergePatchUUID;
	}

	/// <summary>
	/// True if the manifest is for this install's patch rather than one imported from another player.
	/// </summary>
	public bool IsOwnPatch(MergePatchManifest manifest)
	{
		return manifest != null && !String.IsNullOrEmpty(Settings?.MergePatchUUID) && String.Equals(manifest.PatchUUID, Settings.MergePatchUUID, StringComparison.OrdinalIgnoreCase);
	}
	#endregion

	#region Decisions
	/// <summary>
	/// Loads the saved decisions from Data/MergeDecisions.json.
	/// </summary>
	public void LoadDecisions()
	{
		var path = DecisionsFilePath;
		MergeDecisionStore decisions;
		try
		{
			decisions = MergeDecisionStore.Load(path);
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error loading merge decisions from '{path}':\n{ex}");
			decisions = new MergeDecisionStore();
		}
		lock (_decisionsLock)
		{
			_decisions = decisions;
		}
		RxApp.MainThreadScheduler.Schedule(() => DecisionsVersion++);
	}

	private void SaveDecisionsFile()
	{
		var path = DecisionsFilePath;
		try
		{
			lock (_decisionsLock)
			{
				_decisions.Save(path);
			}
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error saving merge decisions to '{path}':\n{ex}");
		}
		RxApp.MainThreadScheduler.Schedule(() => DecisionsVersion++);
	}

	/// <summary>
	/// Records the user's choice for one field in the window and merges the record again, in place. Saves the decisions.
	/// </summary>
	public void Decide(MergeRecordResult result, string fieldName, string chosenModUUID, string customValue)
	{
		lock (_decisionsLock)
		{
			Pipeline.Engine.Decide(result, fieldName, chosenModUUID, customValue, _decisions);
		}
		SaveDecisionsFile();
	}

	/// <summary>
	/// Records the step-through dialog's answers on the results, in place, and saves the choices.
	/// </summary>
	public void ApplyResolution(IReadOnlyList<MergeRecordResult> results, MergeClashResolution resolution)
	{
		lock (_decisionsLock)
		{
			MergeClashResolver.ApplyResolution(Pipeline.Engine, results, resolution, _decisions);
		}
		if (resolution.Choices.Count > 0)
		{
			SaveDecisionsFile();
		}
	}

	/// <summary>
	/// Forgets a choice, so the field needs a decision again, and merges the record again.
	/// </summary>
	public void RemoveDecision(MergeRecordResult result, string fieldName)
	{
		bool removed;
		lock (_decisionsLock)
		{
			removed = _decisions.Remove(result.Id, fieldName);
			if (removed)
			{
				Pipeline.Engine.Remerge(result, _decisions);
			}
		}
		if (removed)
		{
			SaveDecisionsFile();
		}
	}

	public MergeDecision FindDecision(string recordId, string fieldName)
	{
		lock (_decisionsLock)
		{
			return _decisions.Find(recordId, fieldName);
		}
	}

	/// <summary>
	/// A copy of the saved decisions, safe to use on another thread.
	/// </summary>
	public MergeDecisionStore GetDecisionsSnapshot()
	{
		lock (_decisionsLock)
		{
			return MergeDecisionStore.FromJson(_decisions.ToJson());
		}
	}
	#endregion

	#region Staleness
	private string GetGameDataPath() => Settings?.GameDataPath?.ToRealPath() ?? "";

	private string GetInputFingerprint(List<MergePatchSourceMod> inputs, MergeDecisionStore decisions, out string baseGameFingerprint, out string decisionsFingerprint)
	{
		baseGameFingerprint = BaseGameMergeSources.GetFingerprint(GetGameDataPath());
		decisionsFingerprint = MergePatchFingerprint.GetDecisionsFingerprint(decisions.Decisions);
		return MergePatchFingerprint.GetInputFingerprint(inputs, baseGameFingerprint, RulesVersion ?? "", decisionsFingerprint, GeneratorVersion ?? "");
	}

	/// <summary>
	/// Reads the manifest inside a patch pak, and BG3ModManager's build info if it has it. The manifest is null if the pak has none
	/// or it can't be read.
	/// </summary>
	public static MergePatchManifest ReadManifest(string pakPath, out MergePatchBuildInfo buildInfo)
	{
		buildInfo = null;
		try
		{
			using var source = new PakMergeFileSource(pakPath, "", "");
			var manifestPath = source.GetPaths().FirstOrDefault(MergePatchLayout.IsManifestPath);
			if (manifestPath != null)
			{
				var text = source.ReadText(manifestPath);
				if (!String.IsNullOrEmpty(text))
				{
					var manifest = JsonConvert.DeserializeObject<MergePatchManifest>(text);
					var buildInfoText = source.ReadText(MergePatchLayout.GetBuildInfoPath(manifest.PatchFolder));
					if (!String.IsNullOrEmpty(buildInfoText))
					{
						buildInfo = JsonConvert.DeserializeObject<MergePatchBuildInfo>(buildInfoText);
					}
					return manifest;
				}
			}
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error reading the merge patch manifest from '{pakPath}':\n{ex}");
		}
		return null;
	}

	public static MergePatchManifest ReadManifest(string pakPath) => ReadManifest(pakPath, out _);

	/// <summary>
	/// The installed patch's manifest and build info, cached until the pak changes.
	/// </summary>
	private MergePatchManifest GetInstalledManifest(string pakPath, out MergePatchBuildInfo buildInfo)
	{
		var fingerprint = MergeFingerprintHelper.GetFileFingerprint(pakPath, false);
		lock (_manifestLock)
		{
			if (_cachedManifestPak == null || _cachedManifestPak.FilePath != fingerprint.FilePath || !_cachedManifestPak.Matches(fingerprint))
			{
				_cachedBuildInfo = null;
				_cachedManifest = fingerprint.Size >= 0 ? ReadManifest(pakPath, out _cachedBuildInfo) : null;
				_cachedManifestPak = fingerprint;
			}
			buildInfo = _cachedBuildInfo;
			return _cachedManifest;
		}
	}

	/// <summary>
	/// Works out whether the patch matches the effective load order. Reads file sizes and times, so call it off the main thread.
	/// </summary>
	/// <param name="orderedMods">The effective load order (DivinityModDataLoader.BuildOutputList), with the patch if it's active.</param>
	public MergePatchState GetState(IReadOnlyList<DivinityModData> orderedMods, out MergePatchManifest manifest, out string details)
	{
		manifest = null;
		details = "";
		if (Settings?.EnableMergePatch != true)
		{
			return MergePatchState.Disabled;
		}
		var patchMod = orderedMods.FirstOrDefault(x => x.IsMergePatch);
		var pakPath = patchMod?.FilePath ?? PatchMod?.FilePath ?? PatchPath;
		if (String.IsNullOrEmpty(pakPath) || !File.Exists(pakPath))
		{
			return MergePatchState.NotBuilt;
		}
		manifest = GetInstalledManifest(pakPath, out var buildInfo);
		if (patchMod == null)
		{
			return MergePatchState.Inactive;
		}
		if (manifest == null)
		{
			details = "The patch's manifest couldn't be read.";
			return MergePatchState.Stale;
		}

		var inputs = GetInputMods(orderedMods).Select(ToSourceMod).ToList();
		if (!IsOwnPatch(manifest))
		{
			var comparison = MergePatchManifestMatcher.Compare(manifest, inputs.Select(ToManifestInput).ToList());
			details = String.Join(Environment.NewLine, MergePatchManifestMatcher.GetSummaryLines(comparison));
			return comparison.IsMatch ? MergePatchState.Imported : MergePatchState.ImportedMismatch;
		}

		var decisions = GetDecisionsSnapshot();
		var fingerprint = GetInputFingerprint(inputs, decisions, out var baseGameFingerprint, out var decisionsFingerprint);
		if (buildInfo != null && fingerprint == buildInfo.InputFingerprint)
		{
			return MergePatchState.UpToDate;
		}
		details = String.Join(Environment.NewLine, GetStaleReasons(manifest, buildInfo, inputs, baseGameFingerprint, decisionsFingerprint));
		return MergePatchState.Stale;
	}

	private List<string> GetStaleReasons(MergePatchManifest manifest, MergePatchBuildInfo buildInfo, List<MergePatchSourceMod> inputs, string baseGameFingerprint, string decisionsFingerprint)
	{
		var reasons = new List<string>();
		var local = inputs.Select(ToManifestInput).ToList();
		var comparison = MergePatchManifestMatcher.Compare(manifest, local);
		foreach (var mod in comparison.Missing)
		{
			reasons.Add($"{mod.ModName} was removed from the load order.");
		}
		foreach (var mod in comparison.Extra)
		{
			reasons.Add($"{mod.ModName} was added to the load order.");
		}
		foreach (var mismatch in comparison.VersionMismatches)
		{
			reasons.Add($"{mismatch.Expected.ModName} was updated.");
		}
		if (comparison.OrderDiffers)
		{
			reasons.Add("The load order changed.");
		}
		var built = new Dictionary<string, MergePatchInput>(StringComparer.OrdinalIgnoreCase);
		foreach (var input in manifest.Inputs.Where(x => x != null))
		{
			built.TryAdd(input.ModUUID, input);
		}
		foreach (var input in local)
		{
			if (built.TryGetValue(input.ModUUID, out var builtInput) && builtInput.Version64 == input.Version64 && builtInput.Fingerprint != input.Fingerprint)
			{
				reasons.Add($"{input.ModName}'s pak changed.");
			}
		}
		if (buildInfo == null)
		{
			reasons.Add("The patch has no build information.");
			return reasons;
		}
		if (buildInfo.BaseGameFingerprint != baseGameFingerprint)
		{
			reasons.Add("The game was updated.");
		}
		if (buildInfo.DecisionsFingerprint != decisionsFingerprint)
		{
			reasons.Add("Your merge choices changed.");
		}
		if (buildInfo.RulesVersion != (RulesVersion ?? "") || manifest.GeneratorVersion != (GeneratorVersion ?? ""))
		{
			reasons.Add("BG3ModManager's merge rules changed.");
		}
		if (reasons.Count == 0)
		{
			reasons.Add("A mod's pak was modified.");
		}
		return reasons;
	}

	/// <summary>
	/// Checks the patch against the effective load order in the background, then updates State. Call from the main thread.
	/// If another check starts before this one finishes, this one's result is discarded.
	/// </summary>
	public void CheckState(IEnumerable<DivinityModData> orderedMods)
	{
		var checkId = ++_lastCheckId;
		var order = orderedMods.ToList();
		Observable.Start(() =>
		{
			var state = GetState(order, out var manifest, out var details);
			return (state, manifest, details);
		}, RxApp.TaskpoolScheduler)
		.ObserveOn(RxApp.MainThreadScheduler)
		.Subscribe(x =>
		{
			if (checkId == _lastCheckId)
			{
				InstalledManifest = x.manifest;
				StateDetails = x.details;
				State = x.state;
			}
		}, ex =>
		{
			DivinityApp.Log($"Error checking the merge patch:\n{ex}");
		});
	}
	#endregion

	#region Analyze and Build
	private void SetBusy(bool isBusy)
	{
		RxApp.MainThreadScheduler.Schedule(() => IsBusy = isBusy);
	}

	/// <summary>
	/// Merges the active mods' data without writing anything, in the background.
	/// </summary>
	/// <param name="orderedMods">The effective load order (DivinityModDataLoader.BuildOutputList).</param>
	/// <param name="progress">Called with the progress (0 to 1) and a description, on a background thread.</param>
	public async Task<MergePatchAnalysis> AnalyzeAsync(IReadOnlyList<DivinityModData> orderedMods, Action<double, string> progress, CancellationToken token)
	{
		var mods = GetInputMods(orderedMods);
		return await Observable.Start(() => Analyze(mods, progress, token), RxApp.TaskpoolScheduler);
	}

	private MergePatchAnalysis Analyze(List<DivinityModData> mods, Action<double, string> progress, CancellationToken token)
	{
		var analysis = new MergePatchAnalysis();
		var pipeline = Pipeline;
		var gameDataPath = GetGameDataPath();
		if (String.IsNullOrEmpty(gameDataPath) || !Directory.Exists(gameDataPath))
		{
			analysis.Error = "The game's Data folder wasn't found. Set the Game Data Path in the preferences.";
			return analysis;
		}

		progress?.Invoke(0.05, "Checking mods...");
		analysis.Inputs = mods.Select(ToSourceMod).ToList();
		analysis.RulesVersion = RulesVersion ?? "";
		var decisions = GetDecisionsSnapshot();
		analysis.InputFingerprint = GetInputFingerprint(analysis.Inputs, decisions, out var baseGameFingerprint, out _);
		analysis.BaseGameFingerprint = baseGameFingerprint;

		var modSources = new List<PakMergeFileSource>();
		try
		{
			using var baseGame = new BaseGameMergeSources(gameDataPath, false, Language);
			progress?.Invoke(0.15, "Reading base game data...");
			var baseSources = baseGame.GetSources();
			token.ThrowIfCancellationRequested();

			foreach (var input in analysis.Inputs.Where(x => x.HasMergeData))
			{
				modSources.Add(new PakMergeFileSource(input.PakPath, input.UUID, input.Name));
			}
			progress?.Invoke(0.35, $"Merging data from {modSources.Count} mod(s)...");
			analysis.Results = pipeline.Analyze(baseSources, modSources, decisions, token) ?? new List<MergeRecordResult>();
			analysis.Success = true;
			progress?.Invoke(0.7, $"Found {analysis.Results.Count} record(s) changed by more than one mod.");
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error merging mod data:\n{ex}");
			analysis.Error = $"Error merging mod data: {ex.Message}";
		}
		finally
		{
			foreach (var source in modSources)
			{
				source.Dispose();
			}
		}
		return analysis;
	}

	/// <summary>
	/// Merges the active mods' data and writes the patch. If fields need a decision, resolveClashes is called first
	/// (the step-through dialog); its choices are saved even if the user cancels.
	/// </summary>
	/// <param name="orderedMods">The effective load order (DivinityModDataLoader.BuildOutputList).</param>
	/// <param name="resolveClashes">Asks the user about each clash. If null, the build fails when there are clashes.</param>
	/// <param name="progress">Called with the progress (0 to 1) and a description, on a background thread.</param>
	/// <param name="analysis">Results already reviewed in the Merge Patch window, to build from instead of merging again. Optional.</param>
	public async Task<MergePatchBuildResult> BuildAsync(IReadOnlyList<DivinityModData> orderedMods, Func<IReadOnlyList<MergeClash>, Task<MergeClashResolution>> resolveClashes,
		Action<double, string> progress, CancellationToken token, MergePatchAnalysis analysis = null)
	{
		var result = new MergePatchBuildResult();
		if (!await _buildLock.WaitAsync(0))
		{
			result.Message = "The merge patch is already being built.";
			return result;
		}
		SetBusy(true);
		try
		{
			var uuid = await Observable.Start(GetPatchUUID, RxApp.MainThreadScheduler);
			if (analysis == null || !analysis.Success)
			{
				analysis = await AnalyzeAsync(orderedMods, progress, token);
			}
			result.Analysis = analysis;
			if (!analysis.Success)
			{
				result.Message = analysis.Error;
				return result;
			}

			var clashes = MergeClashResolver.GetClashes(analysis.Results);
			if (clashes.Count > 0)
			{
				if (resolveClashes == null)
				{
					result.Message = $"{clashes.Count} clash(es) need a decision. Open Tools > Merge Patch to resolve them.";
					return result;
				}
				progress?.Invoke(0.7, $"Waiting for {clashes.Count} decision(s)...");
				var resolution = await resolveClashes(clashes);
				await Observable.Start(() => ApplyResolution(analysis.Results, resolution), RxApp.TaskpoolScheduler);
				if (!resolution.Completed)
				{
					result.Cancelled = true;
					result.Message = "The merge patch wasn't rebuilt. The choices you made are saved.";
					return result;
				}
				var remaining = analysis.NeedsDecisionCount;
				if (remaining > 0)
				{
					result.Message = $"{remaining} record(s) still need a decision.";
					return result;
				}
			}

			progress?.Invoke(0.8, "Writing the patch...");
			await Observable.Start(() => WritePatch(uuid, analysis, result, token), RxApp.TaskpoolScheduler);
			progress?.Invoke(1.0, result.Message);
		}
		catch (OperationCanceledException)
		{
			result.Cancelled = true;
			result.Message = "Cancelled building the merge patch.";
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error building the merge patch:\n{ex}");
			result.Message = $"Error building the merge patch: {ex.Message}";
		}
		finally
		{
			SetBusy(false);
			_buildLock.Release();
		}
		return result;
	}

	private static List<MergePatchDependency> GetDependencies(IEnumerable<MergePatchSourceMod> contributors)
	{
		return contributors.Select(x => new MergePatchDependency
		{
			UUID = x.UUID,
			Folder = x.Folder,
			Name = x.Name,
			Version64 = x.Version64
		}).ToList();
	}

	/// <summary>
	/// The files a build would write for the analysis, without writing anything (for "View Output Files"). Leaves out the build info.
	/// </summary>
	public Dictionary<string, string> PreviewFiles(MergePatchAnalysis analysis)
	{
		var uuid = String.IsNullOrEmpty(Settings?.MergePatchUUID) ? Guid.Empty.ToString() : Settings.MergePatchUUID;
		var version = InstalledManifest != null && IsOwnPatch(InstalledManifest) ? InstalledManifest.Version64 : MergePatchLayout.InitialVersion;
		var identity = MergePatchLayout.CreateIdentity(uuid, version, GetDependencies(analysis.GetContributingMods()));
		var manifest = new MergePatchManifest
		{
			GeneratorVersion = GeneratorVersion ?? "",
			OrderHash = MergePatchFileBuilder.ComputeOrderHash(analysis.Inputs.Select(x => x.UUID))
		};
		manifest.Inputs.Add(new MergePatchInput { ModUUID = MergeRecordLayer.BaseGameUUID, ModName = "Base Game", Fingerprint = analysis.BaseGameFingerprint });
		manifest.Inputs.AddRange(analysis.Inputs.Select(ToManifestInput));
		return Pipeline.BuildFiles(analysis.Results, identity, manifest);
	}

	private void WritePatch(string uuid, MergePatchAnalysis analysis, MergePatchBuildResult result, CancellationToken token)
	{
		var contributors = analysis.GetContributingMods();
		var dependencies = GetDependencies(contributors);

		var decisions = GetDecisionsSnapshot();
		var buildInfo = new MergePatchBuildInfo
		{
			InputFingerprint = GetInputFingerprint(analysis.Inputs, decisions, out var baseGameFingerprint, out var decisionsFingerprint),
			BaseGameFingerprint = baseGameFingerprint,
			RulesVersion = analysis.RulesVersion,
			DecisionsFingerprint = decisionsFingerprint,
			RecordCount = analysis.Results.Count(x => x.Merged != null),
			DefaultedCount = analysis.Results.Count(x => x.Status == MergeStatus.DefaultedToLaterMod),
			ContributingModUUIDs = contributors.Select(x => x.UUID).ToList()
		};

		var manifest = new MergePatchManifest
		{
			GeneratorVersion = GeneratorVersion ?? "",
			OrderHash = MergePatchFileBuilder.ComputeOrderHash(analysis.Inputs.Select(x => x.UUID))
		};
		manifest.Inputs.Add(new MergePatchInput { ModUUID = MergeRecordLayer.BaseGameUUID, ModName = "Base Game", Fingerprint = baseGameFingerprint });
		manifest.Inputs.AddRange(analysis.Inputs.Select(ToManifestInput));

		// Keep the previous version if the content didn't change; the version is left out of the content hash
		MergePatchBuildInfo previousBuildInfo = null;
		var previous = File.Exists(PatchPath) ? ReadManifest(PatchPath, out previousBuildInfo) : null;
		var isSamePatch = previous != null && String.Equals(previous.PatchUUID, uuid, StringComparison.OrdinalIgnoreCase);
		var version = isSamePatch ? previous.Version64 : 0;
		var identity = MergePatchLayout.CreateIdentity(uuid, version, dependencies);
		var files = Pipeline.BuildFiles(analysis.Results, identity, manifest);
		var excluded = new string[] { MergePatchLayout.GetMetaPath(identity.Folder), MergePatchLayout.GetManifestPath(identity.Folder), MergePatchLayout.GetBuildInfoPath(identity.Folder) };
		buildInfo.ContentHash = MergePatchFingerprint.GetContentHash(files, excluded, dependencies);
		result.ContentChanged = !isSamePatch || previousBuildInfo == null || previousBuildInfo.ContentHash != buildInfo.ContentHash;
		if (result.ContentChanged)
		{
			identity.Version64 = MergePatchLayout.GetNextVersion(version);
			files = Pipeline.BuildFiles(analysis.Results, identity, manifest);
		}
		manifest.PatchUUID = identity.UUID;
		manifest.PatchFolder = identity.Folder;
		manifest.Version64 = identity.Version64;
		files[MergePatchLayout.GetBuildInfoPath(identity.Folder)] = JsonConvert.SerializeObject(buildInfo, Formatting.Indented).Replace("\r\n", "\n") + "\n";

		token.ThrowIfCancellationRequested();
		Directory.CreateDirectory(Path.GetDirectoryName(PatchPath));
		(Writer ?? new LslibMergePatchWriter()).Write(PatchPath, files);

		result.Files = files;
		result.Manifest = manifest;
		result.BuildInfo = buildInfo;
		result.Version64 = identity.Version64;
		result.Success = true;
		var versionText = MergePatchLayout.FormatVersion(identity.Version64);
		if (buildInfo.RecordCount == 0)
		{
			result.Message = $"Built the merge patch (v{versionText}). No records needed merging.";
		}
		else if (result.ContentChanged)
		{
			result.Message = $"Built the merge patch (v{versionText}) with {buildInfo.RecordCount} merged record(s) from {contributors.Count} mod(s).";
		}
		else
		{
			result.Message = $"Rebuilt the merge patch; its content didn't change (v{versionText}).";
		}
		if (buildInfo.DefaultedCount > 0)
		{
			result.Message += $" {buildInfo.DefaultedCount} record(s) use the later mod's values (flagged).";
		}
		DivinityApp.Log(result.Message);
	}

	/// <summary>
	/// Loads the patch pak as a mod, e.g. after building or importing it, with its flags set. Returns null if it can't be read.
	/// </summary>
	public async Task<DivinityModData> LoadPatchModAsync(CancellationToken token)
	{
		if (!File.Exists(PatchPath))
		{
			return null;
		}
		var builtinMods = DivinityApp.IgnoredMods.Items.SafeToDictionary(x => x.Folder, x => x);
		var mod = await DivinityModDataLoader.LoadModDataFromPakAsync(PatchPath, builtinMods, token);
		if (mod != null)
		{
			await Observable.Start(() => ApplyModFlags(mod), RxApp.MainThreadScheduler);
		}
		return mod;
	}

	/// <summary>
	/// Sets the patch in the mod list after it was added, replaced or removed. Call from the main thread.
	/// </summary>
	public void SetPatchMod(DivinityModData mod)
	{
		PatchMod = mod;
	}
	#endregion

	#region Delete, Export and Import
	/// <summary>
	/// Removes the patch pak, keeping it as BG3MM_MergedPatch.pak.bak so it can be restored.
	/// </summary>
	public bool DeletePatch(out string message)
	{
		var path = PatchMod?.FilePath ?? PatchPath;
		try
		{
			if (File.Exists(path))
			{
				File.Move(path, path + LslibMergePatchWriter.BackupExtension, true);
			}
			message = $"Deleted the merge patch. A backup was kept as '{Path.GetFileName(path)}{LslibMergePatchWriter.BackupExtension}'.";
			return true;
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error deleting the merge patch '{path}':\n{ex}");
			message = $"Error deleting the merge patch: {ex.Message}";
			return false;
		}
	}

	/// <summary>
	/// Writes a .zip with the patch pak and its manifest (the mods and versions it was built from), for the host to share.
	/// </summary>
	public bool ExportPatch(string zipPath, out string message)
	{
		var pakPath = PatchMod?.FilePath ?? PatchPath;
		if (!File.Exists(pakPath))
		{
			message = "There's no merge patch to export. Build it first.";
			return false;
		}
		var manifest = ReadManifest(pakPath);
		if (manifest == null)
		{
			message = "The merge patch's manifest couldn't be read. Rebuild the patch first.";
			return false;
		}
		try
		{
			var tempPath = zipPath + ".tmp";
			using (var stream = File.Create(tempPath))
			{
				using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
				archive.CreateEntryFromFile(pakPath, MergePatchLayout.PakFileName, CompressionLevel.NoCompression);
				var entry = archive.CreateEntry(MergePatchFileBuilder.ManifestFileName);
				using var writer = new StreamWriter(entry.Open());
				writer.Write(JsonConvert.SerializeObject(manifest, Formatting.Indented));
			}
			File.Move(tempPath, zipPath, true);
			var modCount = manifest.Inputs.Count(x => x.ModUUID != MergeRecordLayer.BaseGameUUID);
			message = $"Exported the merge patch to '{zipPath}'. Every player needs this patch and the same {modCount} mod(s) in the same order.";
			return true;
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error exporting the merge patch to '{zipPath}':\n{ex}");
			message = $"Error exporting the merge patch: {ex.Message}";
			return false;
		}
	}

	/// <summary>
	/// Reads a shared patch (.zip from Export Patch..., or a .pak) and compares it with the local load order. Call off the main thread.
	/// </summary>
	/// <param name="orderedMods">The local effective load order.</param>
	public MergePatchImportCheck CheckImport(string filePath, IReadOnlyList<DivinityModData> orderedMods)
	{
		var check = new MergePatchImportCheck();
		try
		{
			if (filePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				using var archive = ZipFile.OpenRead(filePath);
				var entry = archive.Entries.FirstOrDefault(x => x.FullName.EndsWith(".pak", StringComparison.OrdinalIgnoreCase));
				if (entry == null)
				{
					check.Error = "The archive doesn't contain a merge patch (.pak).";
					return check;
				}
				check.PakPath = Path.Join(Path.GetTempPath(), $"BG3MM_ImportedPatch_{Guid.NewGuid():N}.pak");
				check.IsTempCopy = true;
				entry.ExtractToFile(check.PakPath, true);
			}
			else
			{
				check.PakPath = filePath;
			}

			check.Manifest = ReadManifest(check.PakPath);
			if (check.Manifest == null)
			{
				check.Error = "This file isn't a BG3ModManager merge patch (it has no BG3MM_MergePatch.json).";
				return check;
			}
			var local = GetInputMods(orderedMods).Select(ToSourceMod).Select(ToManifestInput).ToList();
			check.Comparison = MergePatchManifestMatcher.Compare(check.Manifest, local);
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error reading the shared merge patch '{filePath}':\n{ex}");
			check.Error = $"Error reading the file: {ex.Message}";
		}
		return check;
	}

	/// <summary>
	/// Deletes the temporary pak CheckImport extracted from a .zip, if there is one. The picked file itself is never deleted.
	/// Call when the import is done, whether it was installed, declined or failed.
	/// </summary>
	public static void DeleteTempCopy(MergePatchImportCheck check)
	{
		if (check == null || !check.IsTempCopy || String.IsNullOrEmpty(check.PakPath))
		{
			return;
		}
		try
		{
			if (File.Exists(check.PakPath))
			{
				File.Delete(check.PakPath);
			}
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error deleting the temporary merge patch '{check.PakPath}':\n{ex}");
		}
	}

	/// <summary>
	/// Installs a checked shared patch as Mods/BG3MM_MergedPatch.pak, keeping the current patch as a .bak.
	/// Doesn't delete the temporary copy (DeleteTempCopy).
	/// </summary>
	public bool InstallImportedPatch(MergePatchImportCheck check, out string message)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(PatchPath));
			if (File.Exists(PatchPath))
			{
				File.Copy(PatchPath, PatchPath + LslibMergePatchWriter.BackupExtension, true);
			}
			File.Copy(check.PakPath, PatchPath, true);
			message = $"Imported the merge patch v{MergePatchLayout.FormatVersion(check.Manifest.Version64)}.";
			return true;
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error installing the shared merge patch:\n{ex}");
			message = $"Error installing the merge patch: {ex.Message}";
			return false;
		}
	}
	#endregion

	public MergePatchService()
	{
		State = MergePatchState.Unknown;
		StateDetails = "";
		Writer = new LslibMergePatchWriter();
		Pipeline = new MergePatchPipeline();
		RulesVersion = MergeRulesLoader.ComputeHash(Pipeline.Engine.Rules);
	}
}
