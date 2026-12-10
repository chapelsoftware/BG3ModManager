namespace DivinityModManager.Models.Merging;

/// <summary>
/// The argument positions that identify what a call to one function is about, e.g. ActionResource(Rage,2,0) is about [0, 2]: the resource and its level.
/// </summary>
public class MergeClashKeyRule
{
	public string Function { get; set; }
	public List<int> Args { get; set; }

	public override string ToString() => $"[MergeClashKeyRule] Function({Function}) Args({String.Join(",", Args)})";

	public MergeClashKeyRule()
	{
		Function = "";
		Args = new List<int>();
	}
}
