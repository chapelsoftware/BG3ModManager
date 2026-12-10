namespace DivinityModManager.Models.Merging;

/// <summary>
/// The outcome of merging the active mods' data, before anything is written.
/// </summary>
public class MergePatchAnalysis
{
	public bool Success { get; set; }

	/// <summary>
	/// Why the analysis failed, for the user.
	/// </summary>
	public string Error { get; set; }

	public List<MergeRecordResult> Results { get; set; }

	/// <summary>
	/// The effective load order the analysis used, without the patch.
	/// </summary>
	public List<MergePatchSourceMod> Inputs { get; set; }

	public string BaseGameFingerprint { get; set; }
	public string RulesVersion { get; set; }

	/// <summary>
	/// The staleness fingerprint of the inputs, before any new decisions were saved.
	/// </summary>
	public string InputFingerprint { get; set; }

	public int NeedsDecisionCount => Results.Count(x => x.Status == MergeStatus.NeedsDecision);

	/// <summary>
	/// The mods the merged records come from, in load order. These become the patch's dependencies.
	/// </summary>
	public List<MergePatchSourceMod> GetContributingMods()
	{
		var uuids = new HashSet<string>(Results.Where(x => x.Merged != null).SelectMany(x => x.Contenders).Select(x => x.ModUUID));
		return Inputs.Where(x => uuids.Contains(x.UUID)).ToList();
	}

	public override string ToString() => $"[MergePatchAnalysis] Success({Success}) Results({Results.Count}) Inputs({Inputs.Count})";

	public MergePatchAnalysis()
	{
		Error = "";
		Results = new List<MergeRecordResult>();
		Inputs = new List<MergePatchSourceMod>();
		BaseGameFingerprint = "";
		RulesVersion = "";
		InputFingerprint = "";
	}
}

/// <summary>
/// The outcome of building the merge patch.
/// </summary>
public class MergePatchBuildResult
{
	public bool Success { get; set; }

	/// <summary>
	/// True if the user cancelled the step-through dialog or the operation was cancelled.
	/// </summary>
	public bool Cancelled { get; set; }

	public string Message { get; set; }

	public MergePatchAnalysis Analysis { get; set; }
	public MergePatchManifest Manifest { get; set; }
	public MergePatchBuildInfo BuildInfo { get; set; }
	public long Version64 { get; set; }

	/// <summary>
	/// The files written to the pak, for "View output files".
	/// </summary>
	public Dictionary<string, string> Files { get; set; }

	/// <summary>
	/// False if the rebuild produced the same content as before, so the version wasn't bumped.
	/// </summary>
	public bool ContentChanged { get; set; }

	public override string ToString() => $"[MergePatchBuildResult] Success({Success}) Cancelled({Cancelled}) Message({Message})";

	public MergePatchBuildResult()
	{
		Message = "";
		Files = new Dictionary<string, string>();
	}
}

/// <summary>
/// A shared patch the user picked in Import Patch..., checked against the local load order before it's installed.
/// </summary>
public class MergePatchImportCheck
{
	/// <summary>
	/// The pak to install: the picked file, or a temporary copy extracted from a .zip.
	/// </summary>
	public string PakPath { get; set; }

	/// <summary>
	/// True if PakPath is a temporary copy extracted from a .zip, deleted once the import is done (MergePatchService.DeleteTempCopy).
	/// </summary>
	public bool IsTempCopy { get; set; }

	public MergePatchManifest Manifest { get; set; }
	public MergePatchManifestComparison Comparison { get; set; }

	/// <summary>
	/// Why the file can't be imported, for the user. Empty if it can.
	/// </summary>
	public string Error { get; set; }

	public bool CanImport => String.IsNullOrEmpty(Error) && Manifest != null;

	public override string ToString() => $"[MergePatchImportCheck] PakPath({PakPath}) IsTempCopy({IsTempCopy}) CanImport({CanImport}) Error({Error})";

	public MergePatchImportCheck()
	{
		PakPath = "";
		Error = "";
	}
}
