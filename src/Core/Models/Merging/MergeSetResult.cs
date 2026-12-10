namespace DivinityModManager.Models.Merging;

/// <summary>
/// The outcome of a set 3-way merge of list items or child nodes (see MergeThreeWay.MergeSet).
/// </summary>
public class MergeSetResult<T>
{
	/// <summary>
	/// Unchanged (no mod or one mod changes the list), AutoMerged (the changes combine) or NeedsDecision (items clash).
	/// </summary>
	public MergeStatus Status { get; set; }

	/// <summary>
	/// The merged items. For NeedsDecision, each clash is settled in favour of the last mod involved.
	/// </summary>
	public List<T> Items { get; set; }

	/// <summary>
	/// The positions of the mods whose list differs from the base, in load order.
	/// </summary>
	public List<int> ChangedBy { get; set; }

	/// <summary>
	/// True when several different changes were combined, so Items come from Union rather than from one mod's list.
	/// </summary>
	public bool Combined { get; set; }

	/// <summary>
	/// Base items no mod removes, in base order.
	/// </summary>
	public List<T> Kept { get; set; }

	/// <summary>
	/// Base items removed by at least one mod, in base order, with the mods that remove them.
	/// </summary>
	public List<MergeSetEntry<T>> Removed { get; set; }

	/// <summary>
	/// Items not in the base, in load order of the first mod that adds them, with the mods that add them.
	/// </summary>
	public List<MergeSetEntry<T>> Added { get; set; }

	/// <summary>
	/// Kept then added items, before clashes are settled.
	/// </summary>
	public List<T> Union { get; set; }

	public List<string> UnionTexts { get; set; }

	/// <summary>
	/// Groups of different items that are about the same thing (same clash key) and that no single version has together.
	/// </summary>
	public List<MergeClashGroup<T>> ClashGroups { get; set; }

	/// <summary>
	/// The item texts of each mod's list, by mod position.
	/// </summary>
	public List<HashSet<string>> ModTexts { get; set; }

	public int LatestChange => ChangedBy.Count > 0 ? ChangedBy[ChangedBy.Count - 1] : -1;

	public override string ToString() => $"[MergeSetResult] Status({Status}) Items({Items.Count}) Added({Added.Count}) Removed({Removed.Count}) Clashes({ClashGroups.Count})";

	public MergeSetResult()
	{
		Items = new List<T>();
		ChangedBy = new List<int>();
		Kept = new List<T>();
		Removed = new List<MergeSetEntry<T>>();
		Added = new List<MergeSetEntry<T>>();
		Union = new List<T>();
		UnionTexts = new List<string>();
		ClashGroups = new List<MergeClashGroup<T>>();
		ModTexts = new List<HashSet<string>>();
	}
}
