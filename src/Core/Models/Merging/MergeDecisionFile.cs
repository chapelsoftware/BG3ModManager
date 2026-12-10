namespace DivinityModManager.Models.Merging;

/// <summary>
/// The saved form of the user's merge decisions (MergeDecisions.json).
/// </summary>
public class MergeDecisionFile
{
	public int Version { get; set; }

	/// <summary>
	/// Sorted by RecordId, then FieldName.
	/// </summary>
	public List<MergeDecision> Decisions { get; set; }

	public override string ToString() => $"[MergeDecisionFile] Version({Version}) Decisions({Decisions.Count})";

	public MergeDecisionFile()
	{
		Version = 1;
		Decisions = new List<MergeDecision>();
	}
}
