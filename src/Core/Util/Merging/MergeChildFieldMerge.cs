using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// A list of keyed child nodes merged as a set, e.g. a Progression's SubClasses by Object GUID or a ClassDescription's Tags.
/// </summary>
internal class MergeChildFieldMerge : MergeSetFieldMerge<MergeChildNode>
{
	private readonly MergeKindRules _rules;

	public override bool AllowsCustomValue => false;

	protected override void UpdateMergedValue(int sourceIndex)
	{
		Result.MergedValue = Describe(MergedItems);
	}

	private string Describe(List<MergeChildNode> nodes)
	{
		if (nodes == null)
		{
			return null;
		}
		return MergeTextUtils.JoinList(nodes.Select(x => MergeChildNodes.GetDisplay(x, _rules)));
	}

	public MergeChildFieldMerge(string name, string noun, MergeKindRules rules, List<MergeChildNode> baseItems, List<MergeRecordLayer> layers, List<List<MergeChildNode>> modItems, Func<MergeChildNode, string> getClashKey = null)
		: base(name, noun, layers, x => MergeChildNodes.GetDisplay(x, rules))
	{
		_rules = rules;
		Target = MergeFieldTarget.Children;

		Result.BaseValue = Describe(baseItems);
		for (var i = 0; i < layers.Count; i++)
		{
			Result.ModValues.Add(new KeyValuePair<string, string>(layers[i].ModUUID, Describe(modItems[i])));
		}

		Initialize(baseItems, modItems, MergeChildNodes.GetSignature, getClashKey ?? (x => MergeChildNodes.GetClashKey(x, rules)));
		UpdateMergedValue(-1);
	}
}
