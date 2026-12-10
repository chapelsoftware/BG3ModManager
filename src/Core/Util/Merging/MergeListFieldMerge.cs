using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// A ';'-separated field merged as a set of items, e.g. a SpellList's Spells or a Progression's Selectors.
/// </summary>
internal class MergeListFieldMerge : MergeSetFieldMerge<string>
{
	private readonly string _baseValue;
	private readonly List<string> _values;
	private readonly List<string> _valueTypes;
	private readonly string _baseValueType;

	public override bool AllowsCustomValue => true;

	protected override void UpdateMergedValue(int sourceIndex)
	{
		if (sourceIndex >= 0)
		{
			Result.MergedValue = _values[sourceIndex];
			ValueType = PickValueType(sourceIndex);
		}
		else
		{
			Result.MergedValue = MergedItems.Count > 0 ? MergeTextUtils.JoinList(MergedItems) : null;
			ValueType = PickValueType(LatestChange);
		}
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

	public MergeListFieldMerge(string name, MergeListFieldRule rule, string baseValue, string baseValueType, List<MergeRecordLayer> layers, List<string> values, List<string> valueTypes)
		: base(name, rule?.Noun, layers, x => x)
	{
		_baseValue = baseValue;
		_values = values;
		_valueTypes = valueTypes;
		_baseValueType = baseValueType ?? "";

		Result.BaseValue = baseValue;
		for (var i = 0; i < layers.Count; i++)
		{
			Result.ModValues.Add(new KeyValuePair<string, string>(layers[i].ModUUID, values[i]));
		}

		var baseItems = baseValue != null ? MergeTextUtils.SplitList(baseValue) : null;
		var modItems = values.Select(x => x != null ? MergeTextUtils.SplitList(x) : null).ToList();
		Initialize(baseItems, modItems, x => x, x => MergeTextUtils.GetClashKey(x, rule));

		if (Set.Combined)
		{
			UpdateMergedValue(-1);
		}
		else if (Set.ChangedBy.Count == 0)
		{
			Result.MergedValue = _baseValue;
			ValueType = PickValueType(-1);
		}
		else
		{
			UpdateMergedValue(Set.LatestChange);
		}
	}
}
