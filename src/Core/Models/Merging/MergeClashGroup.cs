namespace DivinityModManager.Models.Merging;

/// <summary>
/// Different items about the same thing, e.g. SelectSpells(X,2) from one mod and SelectSpells(X,3) from another.
/// </summary>
public class MergeClashGroup<T>
{
	public string Key { get; set; }
	public List<T> Items { get; set; }
	public List<string> Texts { get; set; }

	public override string ToString() => $"[MergeClashGroup] Key({Key}) Items({String.Join(";", Texts)})";

	public MergeClashGroup()
	{
		Key = "";
		Items = new List<T>();
		Texts = new List<string>();
	}
}
