namespace DivinityModManager.Models.Merging;

/// <summary>
/// The user's saved choices for fields the mods disagree on, keyed by record Id and field name.
/// MergePatchService keeps them in Data/MergeDecisions.json and passes them to the merge engine on every analysis.
/// </summary>
public interface IMergeDecisionStore
{
	/// <summary>
	/// The saved choice for a field, or null if there isn't one. The choice may be out of date: compare its ContenderFingerprint
	/// with MergePatchFingerprint.GetContenderFingerprint for the current values.
	/// </summary>
	MergeDecision GetDecision(string recordId, string fieldName);

	IReadOnlyList<MergeDecision> GetDecisions();

	/// <summary>
	/// Adds or replaces the choice for the decision's record and field.
	/// </summary>
	void SetDecision(MergeDecision decision);

	bool RemoveDecision(string recordId, string fieldName);
}
