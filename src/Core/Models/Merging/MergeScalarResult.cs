namespace DivinityModManager.Models.Merging;

/// <summary>
/// The outcome of a 3-way merge of one whole value (see MergeThreeWay.MergeScalar).
/// </summary>
public class MergeScalarResult
{
	/// <summary>
	/// Unchanged (no mod or one mod changes it), AutoMerged (several mods make the same change) or NeedsDecision.
	/// </summary>
	public MergeStatus Status { get; set; }

	/// <summary>
	/// The merged value. For NeedsDecision, the value of the last mod that changes it.
	/// </summary>
	public string Value { get; set; }

	/// <summary>
	/// The positions of the mods whose value differs from the base, in load order.
	/// </summary>
	public List<int> ChangedBy { get; set; }

	/// <summary>
	/// The position of the last mod that changes the value, or -1.
	/// </summary>
	public int LatestChange => ChangedBy.Count > 0 ? ChangedBy[ChangedBy.Count - 1] : -1;

	public override string ToString() => $"[MergeScalarResult] Status({Status}) Value({Value})";

	public MergeScalarResult()
	{
		ChangedBy = new List<int>();
	}
}
