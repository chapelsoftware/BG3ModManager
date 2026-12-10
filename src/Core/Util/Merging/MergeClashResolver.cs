using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Connects the step-through dialog to the merge engine: lists the clashes and applies the user's answers.
/// </summary>
public static class MergeClashResolver
{
	/// <summary>
	/// The fields still needing a decision, record by record.
	/// </summary>
	public static List<MergeClash> GetClashes(IEnumerable<MergeRecordResult> results)
	{
		return MergeEngine.GetPendingDecisions(results).Select(x => new MergeClash { Record = x.Key, Field = x.Value }).ToList();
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
	/// Records each choice in the decision store and merges its record again, then, if asked, lets the later mod win for the rest.
	/// Returns the number of fields settled.
	/// </summary>
	public static int ApplyResolution(MergeEngine engine, IReadOnlyList<MergeRecordResult> results, MergeClashResolution resolution, MergeDecisionStore decisions)
	{
		var count = 0;
		foreach (var choice in resolution.Choices.Where(x => x.Clash?.Record != null && x.Clash.Field != null))
		{
			var custom = String.IsNullOrEmpty(choice.ChosenModUUID) ? (choice.CustomValue ?? "") : null;
			engine.Decide(choice.Clash.Record, choice.Clash.Field.Name, choice.ChosenModUUID, custom, decisions);
			count++;
		}
		if (resolution.UseLaterModForRest)
		{
			count += engine.UseLaterModForRemaining(results, decisions);
		}
		return count;
	}
}
