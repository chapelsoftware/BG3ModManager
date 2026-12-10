using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// A field compared as a whole value: numbers, names, GUIDs, and code-like values such as functors and conditions.
/// </summary>
internal class MergeScalarFieldMerge : MergeFieldMerge
{
	private readonly List<string> _values;
	private readonly List<string> _valueTypes;
	private readonly string _baseValueType;
	private readonly MergeScalarResult _scalar;

	public override bool AllowsCustomValue => true;
	public override int LatestChange => _scalar.LatestChange;

	public override void Choose(int modIndex) => TakeWholeValue(modIndex);

	public override void TakeWholeValue(int modIndex)
	{
		Result.MergedValue = _values[modIndex];
		Result.ChosenModUUID = Layers[modIndex].ModUUID;
		ValueType = PickValueType(modIndex);
	}

	private string PickValueType(int modIndex)
	{
		if (modIndex >= 0 && !String.IsNullOrEmpty(_valueTypes[modIndex]))
		{
			return _valueTypes[modIndex];
		}
		if (!String.IsNullOrEmpty(_baseValueType))
		{
			return _baseValueType;
		}
		return _valueTypes.LastOrDefault(x => !String.IsNullOrEmpty(x)) ?? "";
	}

	private string Explain()
	{
		var name = Result.Name;
		var changed = _scalar.ChangedBy;
		if (changed.Count == 0)
		{
			return MergeExplanations.DescribeNoChange(name);
		}
		if (changed.Count == 1)
		{
			return MergeExplanations.DescribeScalarSingleChange(name, GetModName(changed[0]), Result.BaseValue, _values[changed[0]]);
		}
		if (_scalar.Status == MergeStatus.AutoMerged)
		{
			return MergeExplanations.DescribeScalarSameChange(name, GetModNames(changed), _values[changed[0]]);
		}
		var namesAndValues = changed.Select(i => new KeyValuePair<string, string>(GetModName(i), _values[i])).ToList();
		return MergeExplanations.DescribeScalarClash(name, namesAndValues);
	}

	public MergeScalarFieldMerge(string name, string baseValue, string baseValueType, List<MergeRecordLayer> layers, List<string> values, List<string> valueTypes) : base(name, layers)
	{
		_values = values;
		_valueTypes = valueTypes;
		_baseValueType = baseValueType ?? "";

		Result.BaseValue = baseValue;
		for (var i = 0; i < layers.Count; i++)
		{
			Result.ModValues.Add(new KeyValuePair<string, string>(layers[i].ModUUID, values[i]));
		}

		_scalar = MergeThreeWay.MergeScalar(baseValue, values);
		Result.Status = _scalar.Status;
		Result.MergedValue = _scalar.Value;
		ValueType = PickValueType(_scalar.LatestChange);
		if (_scalar.ChangedBy.Count == 1)
		{
			Result.ChosenModUUID = layers[_scalar.LatestChange].ModUUID;
		}
		Result.Explanation = Explain();
	}
}
