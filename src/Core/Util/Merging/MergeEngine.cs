using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges the records that two or more mods change. For each record the base (what came before the competing mods) is compared
/// with each mod's version; compatible changes are combined, and clashes become decisions the user makes once and that are remembered.
/// The same input, rules and decisions always give the same results.
/// </summary>
public class MergeEngine
{
	public MergeRules Rules { get; }

	private MergeRecordMerger GetMerger(MergeRecordKind kind)
	{
		switch (kind)
		{
			case MergeRecordKind.StatsEntry:
				return new MergeStatsEntryMerger(Rules);
			case MergeRecordKind.Progression:
				return new MergeProgressionMerger(Rules);
			case MergeRecordKind.LocaHandle:
				return new MergeLocaMerger(Rules);
			case MergeRecordKind.RootTemplate:
				return new MergeRootTemplateMerger(Rules);
			case MergeRecordKind.TreasureTable:
				return new MergeTreasureTableMerger(Rules);
			case MergeRecordKind.Equipment:
				return new MergeEquipmentMerger(Rules);
			default:
				return new MergeLsxNodeMerger(Rules, kind);
		}
	}

	/// <summary>
	/// Merges each record two or more mods change (as found by LayeredRecordStore). Results are sorted by kind, then key.
	/// </summary>
	/// <param name="decisions">Saved user decisions to apply. Optional.</param>
	/// <param name="defaultToLaterMod">Settle clashes the user hasn't decided in favour of the mod loaded last (DefaultedToLaterMod).</param>
	public List<MergeRecordResult> Merge(IEnumerable<MergeConflictSet> conflicts, MergeDecisionStore decisions = null, bool defaultToLaterMod = false, CancellationToken token = default)
	{
		var results = new List<MergeRecordResult>();
		foreach (var conflict in conflicts)
		{
			token.ThrowIfCancellationRequested();
			if (conflict == null || (conflict.Base == null && conflict.Contenders.All(x => x?.Record == null)))
			{
				continue;
			}
			// Versions that only differ in metadata (e.g. re-saved by a newer toolkit), or that are all the same, aren't a conflict.
			var kindRules = Rules.GetKindRules(conflict.Kind);
			var versions = conflict.Contenders.Select(x => x?.Record).ToList();
			if (MergeRecordMerger.DiffersOnlyInMetadata(conflict.Base, versions, kindRules) || MergeRecordMerger.VersionsAgree(versions, kindRules))
			{
				continue;
			}
			results.Add(Merge(conflict.Base, conflict.Contenders, decisions, defaultToLaterMod));
		}
		return results.OrderBy(x => x.Kind).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
	}

	/// <summary>
	/// Merges one record.
	/// </summary>
	/// <param name="baseRecord">The record before the competing mods, flattened, or null if it's new.</param>
	/// <param name="contenders">Each competing mod's flattened version, in load order.</param>
	public MergeRecordResult Merge(MergeRecord baseRecord, IEnumerable<MergeRecordLayer> contenders, MergeDecisionStore decisions = null, bool defaultToLaterMod = false)
	{
		var layers = contenders.ToList();
		var kind = baseRecord?.Kind ?? layers.Select(x => x?.Record).FirstOrDefault(x => x != null)?.Kind ?? MergeRecordKind.StatsEntry;
		return GetMerger(kind).Merge(baseRecord, layers, decisions, defaultToLaterMod);
	}

	/// <summary>
	/// Merges a record again in place (e.g. after a decision was recorded), keeping any later-mod defaults it already had.
	/// </summary>
	public void Remerge(MergeRecordResult result, MergeDecisionStore decisions, bool defaultToLaterMod = false)
	{
		defaultToLaterMod = defaultToLaterMod || result.Fields.Any(x => x.Status == MergeStatus.DefaultedToLaterMod);
		var fresh = Merge(result.Base, result.Contenders, decisions, defaultToLaterMod);
		result.Contenders = fresh.Contenders;
		result.Merged = fresh.Merged;
		result.Fields = fresh.Fields;
		result.CombinesChanges = fresh.CombinesChanges;
		result.Explanation = fresh.Explanation;
	}

	/// <summary>
	/// Applies the saved decisions to existing results, in place.
	/// </summary>
	public void ApplyDecisions(IEnumerable<MergeRecordResult> results, MergeDecisionStore decisions)
	{
		foreach (var result in results)
		{
			Remerge(result, decisions);
		}
	}

	/// <summary>
	/// Records the user's choice for one field (a mod's version, or a custom value when chosenModUUID is empty) and merges the record again.
	/// </summary>
	public void Decide(MergeRecordResult result, string fieldName, string chosenModUUID, string customValue, MergeDecisionStore decisions)
	{
		var field = result.Fields.FirstOrDefault(x => x.Name == fieldName);
		if (field == null)
		{
			throw new ArgumentException($"Record {result.Id} has no field '{fieldName}'.", nameof(fieldName));
		}
		decisions.Record(result, field, chosenModUUID, customValue);
		Remerge(result, decisions);
	}

	/// <summary>
	/// "Use the later mod for all remaining": every field still needing a decision takes the version of the last mod that changes it,
	/// flagged as DefaultedToLaterMod. Nothing is saved as a user decision. Returns the number of fields settled this way.
	/// </summary>
	public int UseLaterModForRemaining(IEnumerable<MergeRecordResult> results, MergeDecisionStore decisions)
	{
		var count = 0;
		foreach (var result in results)
		{
			var pending = result.Fields.Count(x => x.Status == MergeStatus.NeedsDecision);
			if (pending > 0)
			{
				Remerge(result, decisions, true);
				count += result.Fields.Count(x => x.Status == MergeStatus.DefaultedToLaterMod);
			}
		}
		return count;
	}

	/// <summary>
	/// The fields still needing a decision, record by record, for the step-through prompt.
	/// </summary>
	public static List<KeyValuePair<MergeRecordResult, MergeFieldResult>> GetPendingDecisions(IEnumerable<MergeRecordResult> results)
	{
		return results
			.SelectMany(r => r.Fields.Where(f => f.Status == MergeStatus.NeedsDecision).Select(f => new KeyValuePair<MergeRecordResult, MergeFieldResult>(r, f)))
			.ToList();
	}

	public MergeEngine(MergeRules rules)
	{
		Rules = rules ?? MergeRulesLoader.CreateDefault();
	}

	public MergeEngine() : this(null) { }
}
