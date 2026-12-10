using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Turns the user's answers to unresolved clashes into saved decisions.
/// </summary>
public static class MergeClashResolver
{
	/// <summary>
	/// The fields still needing a decision, in result order, with the user's earlier choice attached when the values changed since.
	/// </summary>
	public static List<MergeClash> GetClashes(IEnumerable<MergeRecordResult> results, IMergeDecisionStore decisions = null)
	{
		var clashes = new List<MergeClash>();
		foreach (var record in results)
		{
			foreach (var field in record.Fields.Where(x => x.Status == MergeStatus.NeedsDecision))
			{
				var previous = decisions?.GetDecision(record.Id, field.Name);
				if (previous != null && previous.ContenderFingerprint == MergePatchFingerprint.GetContenderFingerprint(field))
				{
					// Still valid, so it isn't "previous"; the engine should have applied it
					previous = null;
				}
				clashes.Add(new MergeClash { Record = record, Field = field, PreviousDecision = previous });
			}
		}
		return clashes;
	}

	/// <summary>
	/// The value a mod sets for the field, or null if the mod isn't competing for it or doesn't set it.
	/// </summary>
	public static string GetModValue(MergeFieldResult field, string modUUID)
	{
		foreach (var kvp in field.ModValues)
		{
			if (kvp.Key == modUUID)
			{
				return kvp.Value;
			}
		}
		return null;
	}

	/// <summary>
	/// The mod loaded last among those competing for the field.
	/// </summary>
	public static string GetLaterModUUID(MergeFieldResult field)
	{
		return field.ModValues.Count > 0 ? field.ModValues[field.ModValues.Count - 1].Key : "";
	}

	/// <summary>
	/// A decision to use one mod's value, or a custom value when chosenModUUID is empty.
	/// </summary>
	public static MergeDecision CreateDecision(MergeRecordResult record, MergeFieldResult field, string chosenModUUID, string customValue, DateTimeOffset decidedAt)
	{
		var isCustom = String.IsNullOrEmpty(chosenModUUID);
		return new MergeDecision
		{
			RecordId = record.Id,
			FieldName = field.Name,
			ChosenModUUID = isCustom ? "" : chosenModUUID,
			CustomValue = isCustom ? (customValue ?? "") : null,
			ContenderFingerprint = MergePatchFingerprint.GetContenderFingerprint(field),
			ModValues = field.ModValues.ToList(),
			DecidedAt = decidedAt
		};
	}

	/// <summary>
	/// A flagged decision to let the mod loaded last win ("Use the later mod for all the rest").
	/// </summary>
	public static MergeDecision CreateLaterModDecision(MergeRecordResult record, MergeFieldResult field, DateTimeOffset decidedAt)
	{
		var decision = CreateDecision(record, field, GetLaterModUUID(field), null, decidedAt);
		decision.IsDefaulted = true;
		return decision;
	}

	public static List<MergeDecision> CreateLaterModDecisions(IEnumerable<MergeClash> clashes, DateTimeOffset decidedAt)
	{
		return clashes.Select(x => CreateLaterModDecision(x.Record, x.Field, decidedAt)).ToList();
	}

	/// <summary>
	/// Shows a decision on a result without re-running the merge: sets the merged value, the chosen mod and the status.
	/// The patch itself is always built from a fresh analysis with the decisions saved.
	/// </summary>
	public static void ApplyDecision(MergeFieldResult field, MergeDecision decision)
	{
		if (String.IsNullOrEmpty(decision.ChosenModUUID))
		{
			field.MergedValue = decision.CustomValue;
			field.ChosenModUUID = "";
		}
		else
		{
			field.MergedValue = GetModValue(field, decision.ChosenModUUID);
			field.ChosenModUUID = decision.ChosenModUUID;
		}
		field.Status = decision.IsDefaulted ? MergeStatus.DefaultedToLaterMod : MergeStatus.UserResolved;
	}

	/// <summary>
	/// The mods whose value for the field differs from when the decision was made (including mods that weren't competing then).
	/// </summary>
	public static List<string> GetChangedModUUIDs(MergeDecision previous, MergeFieldResult field)
	{
		var changed = new List<string>();
		var old = new Dictionary<string, string>();
		foreach (var kvp in previous.ModValues)
		{
			old.TryAdd(kvp.Key, kvp.Value);
		}
		foreach (var kvp in field.ModValues)
		{
			if (!old.TryGetValue(kvp.Key, out var oldValue) || oldValue != kvp.Value)
			{
				changed.Add(kvp.Key);
			}
		}
		return changed;
	}
}
