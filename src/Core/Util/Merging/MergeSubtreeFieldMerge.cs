using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// One child node, with everything under it, compared as a whole (e.g. a RootTemplate's inventory list).
/// A subtree changed by one mod is taken from it; different changes by several mods clash. Nothing inside a subtree is merged.
/// </summary>
internal class MergeSubtreeFieldMerge : MergeFieldMerge
{
	private readonly List<MergeChildNode> _nodes;
	private readonly MergeScalarResult _scalar;

	/// <summary>
	/// The merged child, or null if it's removed.
	/// </summary>
	public MergeChildNode MergedNode { get; private set; }

	public override bool AllowsCustomValue => false;
	public override int LatestChange => _scalar.LatestChange;

	public override void Choose(int modIndex) => TakeWholeValue(modIndex);

	public override void TakeWholeValue(int modIndex)
	{
		MergedNode = _nodes[modIndex];
		Result.MergedValue = Result.ModValues[modIndex].Value;
		Result.ChosenModUUID = Layers[modIndex].ModUUID;
	}

	/// <param name="subject">What the child is, in plain language, e.g. "this character's inventory".</param>
	/// <param name="rules">The kind's rules, for comparing subtrees whatever the order they list keyed children in.</param>
	public MergeSubtreeFieldMerge(string name, string subject, MergeKindRules rules, MergeChildNode baseNode, List<MergeRecordLayer> layers, List<MergeChildNode> nodes) : base(name, layers)
	{
		_nodes = nodes;
		Target = MergeFieldTarget.Children;

		// Compared in canonical order, so a version that only lists the same children in another order doesn't change the subtree;
		// it's shown with the base's value.
		var canonicalBase = baseNode != null ? MergeChildNodes.GetCanonicalSignature(baseNode, rules) : null;
		var canonical = nodes.Select(x => x != null ? MergeChildNodes.GetCanonicalSignature(x, rules) : null).ToList();
		Result.BaseValue = baseNode != null ? MergeChildNodes.GetSignature(baseNode) : null;
		var values = nodes.Select((x, i) => x == null ? null : canonical[i] == canonicalBase ? Result.BaseValue : MergeChildNodes.GetSignature(x)).ToList();
		for (var i = 0; i < layers.Count; i++)
		{
			Result.ModValues.Add(new KeyValuePair<string, string>(layers[i].ModUUID, values[i]));
		}

		_scalar = MergeThreeWay.MergeScalar(canonicalBase, canonical);
		Result.Status = _scalar.Status;
		Result.MergedValue = _scalar.LatestChange >= 0 ? values[_scalar.LatestChange] : Result.BaseValue;
		MergedNode = _scalar.LatestChange >= 0 ? nodes[_scalar.LatestChange] : baseNode;

		var changed = _scalar.ChangedBy;
		if (changed.Count == 0)
		{
			Result.Explanation = $"No mod changes {subject}.";
		}
		else if (changed.Count == 1)
		{
			Result.ChosenModUUID = layers[changed[0]].ModUUID;
			var action = values[changed[0]] == null ? "removes" : Result.BaseValue == null ? "adds" : "changes";
			Result.Explanation = $"Only {GetModName(changed[0])} {action} {subject}.";
		}
		else if (_scalar.Status == MergeStatus.AutoMerged)
		{
			Result.Explanation = $"{MergeExplanations.JoinNamesWithQuantifier(GetModNames(changed))} make the same change to {subject}.";
		}
		else
		{
			Result.Explanation = $"{MergeExplanations.JoinNamesWithQuantifier(GetModNames(changed))} change {subject}, in different ways. Parts of it can't be combined, so one version has to be used.";
		}
	}
}
