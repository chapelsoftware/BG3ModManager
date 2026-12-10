namespace DivinityModManager.Models.Merging;

/// <summary>
/// A child node of an LSX record, such as one of a Progression's SubClasses or a ClassDescription's Tags.
/// </summary>
public class MergeChildNode
{
	/// <summary>
	/// The LSX node id, e.g. "SubClass".
	/// </summary>
	public string Id { get; set; }

	/// <summary>
	/// The value children are matched by when merging, e.g. the SubClass's Object GUID. Empty if the child has no key.
	/// </summary>
	public string Key { get; set; }

	public List<MergeField> Fields { get; set; }
	public List<MergeChildNode> Children { get; set; }

	public MergeChildNode Clone()
	{
		return new MergeChildNode
		{
			Id = Id,
			Key = Key,
			Fields = Fields.Select(x => x.Clone()).ToList(),
			Children = Children.Select(x => x.Clone()).ToList()
		};
	}

	public override string ToString() => $"[MergeChildNode] Id({Id}) Key({Key})";

	public MergeChildNode()
	{
		Id = "";
		Key = "";
		Fields = new List<MergeField>();
		Children = new List<MergeChildNode>();
	}
}
