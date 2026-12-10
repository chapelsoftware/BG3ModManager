using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

namespace DivinityModManager.AppServices;

/// <summary>
/// A stand-in for MergePatchPipeline (Util/Merging) with the same members, built from the record store, merge engine and
/// patch file builder. MergePatchService only uses these members, so switching to MergePatchPipeline is a type rename.
/// </summary>
public class MergePatchPipelineShim
{
	public MergeEngine Engine { get; }

	public List<MergeConflictSet> FindConflicts(IReadOnlyList<IMergeFileSource> baseSources, IReadOnlyList<IMergeFileSource> modSources, CancellationToken token = default)
	{
		var store = new LayeredRecordStore(baseSources, modSources);
		return store.FindConflicts(token);
	}

	public List<MergeRecordResult> Analyze(IReadOnlyList<IMergeFileSource> baseSources, IReadOnlyList<IMergeFileSource> modSources, MergeDecisionStore decisions, CancellationToken token = default)
	{
		var conflicts = FindConflicts(baseSources, modSources, token);
		token.ThrowIfCancellationRequested();
		var contested = conflicts.Select(x => new MergeContestedRecord { Base = x.Base, Contenders = x.Contenders });
		return Engine.Merge(contested, decisions);
	}

	public Dictionary<string, string> BuildFiles(IEnumerable<MergeRecordResult> results, MergePatchIdentity identity, MergePatchManifest manifest)
	{
		return MergePatchFileBuilder.Build(identity, results.Where(x => x.Merged != null).Select(x => x.Merged), manifest);
	}

	public MergePatchPipelineShim(MergeRules rules = null)
	{
		Engine = new MergeEngine(rules);
	}
}
