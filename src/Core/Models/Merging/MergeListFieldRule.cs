namespace DivinityModManager.Models.Merging;

/// <summary>
/// A field whose value is a ';'-separated list, merged item by item. Items are compared as exact strings and never split further,
/// so code-like items such as "ActionResource(Rage,2,0)" stay whole.
/// </summary>
public class MergeListFieldRule
{
	public string Name { get; set; }

	/// <summary>
	/// What the items are, in plain language, e.g. "spells".
	/// </summary>
	public string Noun { get; set; }

	/// <summary>
	/// For function-call items: the argument positions (from 0) that, with the function name, say what an item is about.
	/// Two different items with the same function and the same arguments at these positions clash when no single mod has both,
	/// e.g. SelectSpells(X,2) and SelectSpells(X,3) with [0]. Empty means items never clash.
	/// </summary>
	public List<int> ClashKeyArgs { get; set; }

	/// <summary>
	/// Per-function overrides of ClashKeyArgs.
	/// </summary>
	public List<MergeClashKeyRule> FunctionClashKeys { get; set; }

	public override string ToString() => $"[MergeListFieldRule] Name({Name}) Noun({Noun})";

	public MergeListFieldRule()
	{
		Name = "";
		Noun = "";
		ClashKeyArgs = new List<int>();
		FunctionClashKeys = new List<MergeClashKeyRule>();
	}
}
