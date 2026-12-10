namespace DivinityModManager.Models.Merging;

/// <summary>
/// A plain-language name for a field or child node, e.g. "InventoryList" is "inventory".
/// </summary>
public class MergeFieldLabel
{
	public string Name { get; set; }
	public string Label { get; set; }

	public override string ToString() => $"[MergeFieldLabel] Name({Name}) Label({Label})";

	public MergeFieldLabel()
	{
		Name = "";
		Label = "";
	}
}
