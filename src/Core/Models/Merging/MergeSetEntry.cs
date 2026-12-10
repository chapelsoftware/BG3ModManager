namespace DivinityModManager.Models.Merging;

/// <summary>
/// An item added or removed in a set merge, with the positions of the mods that add or remove it.
/// </summary>
public class MergeSetEntry<T>
{
	public T Item { get; set; }
	public string Text { get; set; }
	public List<int> ModIndexes { get; set; }

	public override string ToString() => $"[MergeSetEntry] Text({Text}) Mods({String.Join(",", ModIndexes)})";

	public MergeSetEntry()
	{
		Text = "";
		ModIndexes = new List<int>();
	}
}
