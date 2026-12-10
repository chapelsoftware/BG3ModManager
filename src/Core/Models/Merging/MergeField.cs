namespace DivinityModManager.Models.Merging;

/// <summary>
/// A named value on a record. Stats: a data "Name" "Value" line. LSX: a node attribute. Loca: the text or version.
/// </summary>
public class MergeField
{
	public string Name { get; set; }
	public string Value { get; set; }

	/// <summary>
	/// The LSX attribute type (e.g. "FixedString", "guid", "uint8"). Empty for stats and loca.
	/// </summary>
	public string ValueType { get; set; }

	public MergeField Clone() => new MergeField { Name = Name, Value = Value, ValueType = ValueType };

	public override string ToString() => $"[MergeField] Name({Name}) Value({Value}) ValueType({ValueType})";

	public MergeField()
	{
		Name = "";
		Value = "";
		ValueType = "";
	}
}
