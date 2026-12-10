namespace DivinityModManager.Models.Merging;

/// <summary>
/// How child nodes with one node id are matched between versions, e.g. SubClass nodes by their Object GUID.
/// Child nodes with no key and no attributes (such as SubClasses) are containers, matched by node id and merged inside.
/// </summary>
public class MergeChildKeyRule
{
	public string NodeId { get; set; }

	/// <summary>
	/// The attribute whose value identifies the child.
	/// </summary>
	public string KeyAttribute { get; set; }

	/// <summary>
	/// What the children are, in plain language, e.g. "subclasses".
	/// </summary>
	public string Noun { get; set; }

	public override string ToString() => $"[MergeChildKeyRule] NodeId({NodeId}) KeyAttribute({KeyAttribute})";

	public MergeChildKeyRule()
	{
		NodeId = "";
		KeyAttribute = "";
		Noun = "";
	}
}
