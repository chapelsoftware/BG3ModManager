namespace DivinityModManager.Models.Merging;

/// <summary>
/// The merge engine as MergePatchService sees it: reads the records of the base game and the mods, merges the records
/// two or more mods change, and turns the results into the patch's data files.
/// The real implementation wraps the record store and the per-type mergers.
/// </summary>
public interface IMergeAnalyzer
{
	/// <summary>
	/// Changes whenever the merge rules change, so patches built with older rules are rebuilt. Part of the staleness fingerprint.
	/// </summary>
	string RulesVersion { get; }

	/// <summary>
	/// Merges the records that two or more mods change.
	/// </summary>
	/// <param name="baseSources">The base game layers in load order.</param>
	/// <param name="modSources">The mods in load order (BuildOutputList without the patch), only those with data the merge reads.</param>
	/// <param name="decisions">The user's saved choices. A decision applies only while its ContenderFingerprint matches the current values;
	/// decisions with IsDefaulted give MergeStatus.DefaultedToLaterMod rather than UserResolved.</param>
	/// <returns>One result per record that two or more mods change, including records that can't be merged.</returns>
	List<MergeRecordResult> Analyze(IReadOnlyList<IMergeFileSource> baseSources, IReadOnlyList<IMergeFileSource> modSources, IMergeDecisionStore decisions, CancellationToken token);

	/// <summary>
	/// The patch's data files (path inside the pak -> text) for the merged records, using the patch's mod folder for
	/// Public/&lt;Folder&gt;/... paths. Leaves out meta.lsx and the manifest, which the service writes.
	/// Paths ending in ".loca.xml" or ".lsf.lsx" are converted by IMergePatchWriter.
	/// </summary>
	Dictionary<string, string> CreatePatchFiles(IReadOnlyList<MergeRecordResult> results, string modFolder);
}
