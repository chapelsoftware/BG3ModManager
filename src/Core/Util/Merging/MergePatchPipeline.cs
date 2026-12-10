using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The merge patch from start to finish, with no UI or pak code: find the records two or more mods change,
/// merge them (applying saved decisions), and turn the merged records into the patch's files.
/// Pak reading and writing stay with the caller (IMergeFileSource in, IMergePatchWriter out).
/// </summary>
public class MergePatchPipeline
{
	/// <summary>
	/// The engine, for Decide, UseLaterModForRemaining and GetPendingDecisions on the results of Analyze.
	/// </summary>
	public MergeEngine Engine { get; }

	/// <summary>
	/// Every record that two or more mods change, sorted by kind then key.
	/// </summary>
	/// <param name="baseSources">The base game paks, in layer order.</param>
	/// <param name="modSources">The active mods in effective load order, without the merge patch itself.</param>
	public List<MergeConflictSet> FindConflicts(IReadOnlyList<IMergeFileSource> baseSources, IReadOnlyList<IMergeFileSource> modSources, CancellationToken token = default)
	{
		var store = new LayeredRecordStore(baseSources, modSources, Engine.Rules);
		return store.FindConflicts(token);
	}

	/// <summary>
	/// Finds the conflicts and merges them, applying the saved decisions. Fields still needing a decision keep the later mod's value
	/// in Merged until the user decides (see Engine.Decide and Engine.UseLaterModForRemaining).
	/// </summary>
	public List<MergeRecordResult> Analyze(IReadOnlyList<IMergeFileSource> baseSources, IReadOnlyList<IMergeFileSource> modSources, MergeDecisionStore decisions, CancellationToken token = default)
	{
		var conflicts = FindConflicts(baseSources, modSources, token);
		return Engine.Merge(conflicts, decisions, false, token);
	}

	/// <summary>
	/// The patch's files (path inside the pak -> text), from every result with a merged record. Results left to load order
	/// (Merged is null) aren't written.
	/// </summary>
	public Dictionary<string, string> BuildFiles(IEnumerable<MergeRecordResult> results, MergePatchIdentity identity, MergePatchManifest manifest)
	{
		var records = results.Where(x => x?.Merged != null).Select(x => x.Merged);
		return MergePatchFileBuilder.Build(identity, records, manifest);
	}

	public MergePatchPipeline(MergeRules rules = null)
	{
		Engine = new MergeEngine(rules);
	}
}
