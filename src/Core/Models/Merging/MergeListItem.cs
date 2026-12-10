namespace DivinityModManager.Models.Merging;

/// <summary>
/// One item of a merged list-like field or child node list, for showing "kept / added by X / removed by Y" in the review UI.
/// </summary>
public class MergeListItem
{
	/// <summary>
	/// The item as text, e.g. "Target_Guidance", or a SubClass's Object GUID.
	/// </summary>
	public string Value { get; set; }

	public MergeListItemState State { get; set; }

	/// <summary>
	/// The mods that add (Added) or remove (Removed) the item, by mod UUID, in load order. Empty for Kept.
	/// </summary>
	public List<string> ModUUIDs { get; set; }

	public override string ToString() => $"[MergeListItem] Value({Value}) State({State})";

	public MergeListItem()
	{
		Value = "";
		ModUUIDs = new List<string>();
	}
}
