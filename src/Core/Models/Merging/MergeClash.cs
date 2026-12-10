namespace DivinityModManager.Models.Merging;

/// <summary>
/// One field the mods disagree on and the user hasn't decided yet (MergeStatus.NeedsDecision), as shown in the step-through dialog.
/// </summary>
public class MergeClash
{
	public MergeRecordResult Record { get; set; }
	public MergeFieldResult Field { get; set; }

	/// <summary>
	/// The user's earlier choice for this field, if the mods' values changed since. Null otherwise.
	/// </summary>
	public MergeDecision PreviousDecision { get; set; }

	public string RecordId => Record?.Id ?? "";
	public string FieldName => Field?.Name ?? "";

	public override string ToString() => $"[MergeClash] RecordId({RecordId}) FieldName({FieldName})";
}

/// <summary>
/// How the user answered the step-through dialog.
/// </summary>
public class MergeClashResolution
{
	/// <summary>
	/// False if the user cancelled. Choices made before cancelling are still in Decisions.
	/// </summary>
	public bool Completed { get; set; }

	/// <summary>
	/// The choices made, including "Use the later mod for all the rest" (IsDefaulted).
	/// </summary>
	public List<MergeDecision> Decisions { get; set; }

	public override string ToString() => $"[MergeClashResolution] Completed({Completed}) Decisions({Decisions.Count})";

	public MergeClashResolution()
	{
		Decisions = new List<MergeDecision>();
	}
}
