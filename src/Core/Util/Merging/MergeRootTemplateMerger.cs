using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges a RootTemplate (GameObjects node): top-level attributes 3-way, and each top-level child node compared as a whole subtree,
/// matched by node id and key (or position among same-id siblings when it has no key). Field names for children are "child:Id[Key]".
/// </summary>
internal class MergeRootTemplateMerger : MergeRecordMerger
{
	public const string ChildFieldPrefix = "child:";
	public const string TemplateTypeField = "Type";

	private readonly List<MergeSubtreeFieldMerge> _subtrees = new List<MergeSubtreeFieldMerge>();

	/// <summary>
	/// Each child with its match key: its key, else "#n" for the n-th child (from 0) with that node id and no key.
	/// </summary>
	private List<KeyValuePair<string, MergeChildNode>> GetKeyedChildren(List<MergeChildNode> children)
	{
		var keyed = new List<KeyValuePair<string, MergeChildNode>>();
		var positions = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var child in children)
		{
			var key = MergeChildNodes.GetKey(child, KindRules);
			if (key == "")
			{
				positions.TryGetValue(child.Id, out var position);
				positions[child.Id] = position + 1;
				key = $"#{position}";
			}
			keyed.Add(new KeyValuePair<string, MergeChildNode>($"{child.Id}[{key}]", child));
		}
		return keyed;
	}

	/// <summary>
	/// The template's own type ("character", "item"...), from its Type attribute. The record's Type is the node id, GameObjects.
	/// </summary>
	private static string GetTemplateType(MergeRecord record, string fallback)
	{
		var type = record.GetValue(TemplateTypeField);
		return !String.IsNullOrEmpty(type) ? type.ToLowerInvariant() : fallback;
	}

	private string GetSubject(MergeRecord record, string nodeId)
	{
		var type = GetTemplateType(record, "template");
		var label = KindRules.GetLabel(nodeId);
		return !String.IsNullOrEmpty(label) ? $"this {type}'s {label} ({nodeId})" : $"this {type}'s {nodeId}";
	}

	protected override MergeChildPlan AddChildren(MergeRecord baseRecord, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges)
	{
		_subtrees.Clear();
		var baseChildren = baseRecord != null ? GetKeyedChildren(baseRecord.Children) : new List<KeyValuePair<string, MergeChildNode>>();
		var layerChildren = layers.Select(x => GetKeyedChildren(x.Record.Children)).ToList();

		var slotKeys = new List<string>();
		foreach (var source in new[] { baseChildren }.Concat(layerChildren))
		{
			foreach (var kvp in source)
			{
				if (!slotKeys.Contains(kvp.Key))
				{
					slotKeys.Add(kvp.Key);
				}
			}
		}

		var winner = layers[layers.Count - 1].Record;
		foreach (var slotKey in slotKeys)
		{
			var baseNode = baseChildren.FirstOrDefault(x => x.Key == slotKey).Value;
			var nodes = layerChildren.Select(x => x.FirstOrDefault(y => y.Key == slotKey).Value).ToList();
			var nodeId = (baseNode ?? nodes.First(x => x != null)).Id;
			var merge = new MergeSubtreeFieldMerge(ChildFieldPrefix + slotKey, GetSubject(winner, nodeId), KindRules, baseNode, layers, nodes);
			merges.Add(merge);
			_subtrees.Add(merge);
		}
		return null;
	}

	protected override void ApplySpecialFields(MergeRecord merged, List<MergeFieldMerge> merges)
	{
		merged.Children = _subtrees
			.Where(x => x.MergedNode != null)
			.Select(x => x.MergedNode.Clone())
			.ToList();
	}

	protected override string GetRecordLabel(MergeRecord record)
	{
		var type = GetTemplateType(record, "root");
		var name = record.GetValue("Name");
		return !String.IsNullOrEmpty(name) ? $"the {type} template \"{name}\"" : $"the {type} template {record.Key}";
	}

	public MergeRootTemplateMerger(MergeRules rules) : base(rules, MergeRecordKind.RootTemplate) { }
}
