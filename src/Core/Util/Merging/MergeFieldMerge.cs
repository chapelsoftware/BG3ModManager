using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The merge of one field of a record, which can be re-settled when the user picks a mod or types a value.
/// </summary>
internal abstract class MergeFieldMerge
{
	public MergeFieldResult Result { get; }
	public List<MergeRecordLayer> Layers { get; }
	public MergeFieldTarget Target { get; set; }

	/// <summary>
	/// The LSX attribute type for the merged value.
	/// </summary>
	public string ValueType { get; protected set; }

	public abstract bool AllowsCustomValue { get; }

	/// <summary>
	/// True for a metadata field (MergeKindRules.MetadataFields), which is written but never compared, explained or listed.
	/// </summary>
	public virtual bool IsMetadata => false;

	/// <summary>
	/// The position of the last mod that changes the field, or -1.
	/// </summary>
	public abstract int LatestChange { get; }

	/// <summary>
	/// Settles the field in favour of a mod, keeping other mods' compatible changes where the field type allows it.
	/// </summary>
	public abstract void Choose(int modIndex);

	/// <summary>
	/// Uses a mod's value exactly as it is.
	/// </summary>
	public abstract void TakeWholeValue(int modIndex);

	public virtual void SetCustomValue(string value)
	{
		Result.MergedValue = value;
		Result.ChosenModUUID = "";
	}

	/// <summary>
	/// True if the base and the mods don't all have the same value.
	/// </summary>
	public bool ValuesDiffer => Result.ModValues.Any(x => !String.Equals(x.Value, Result.BaseValue, StringComparison.Ordinal));

	protected string GetModName(int modIndex) => MergeExplanations.GetModName(Layers[modIndex]);

	protected List<string> GetModNames(IEnumerable<int> modIndexes) => modIndexes.Select(GetModName).ToList();

	protected MergeFieldMerge(string name, List<MergeRecordLayer> layers)
	{
		Layers = layers;
		Result = new MergeFieldResult { Name = name };
		ValueType = "";
	}
}
