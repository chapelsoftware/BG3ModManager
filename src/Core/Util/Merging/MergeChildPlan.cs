using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The merge of a record's child nodes: containers are matched by node id and merged inside,
/// and keyed children are merged as sets, one field result per node id.
/// </summary>
internal class MergeChildPlan
{
	private class Slot
	{
		public string NodeId { get; set; }
		public MergeChildNode ContainerTemplate { get; set; }
		public MergeChildPlan Inner { get; set; }
		public bool KeepIfEmpty { get; set; }
		public MergeChildFieldMerge Items { get; set; }
	}

	private readonly List<Slot> _slots = new List<Slot>();

	/// <summary>
	/// The merged children, in order: base order, then children new in the mods in load order.
	/// </summary>
	public List<MergeChildNode> Build()
	{
		var nodes = new List<MergeChildNode>();
		foreach (var slot in _slots)
		{
			if (slot.Inner != null)
			{
				var inner = slot.Inner.Build();
				if (inner.Count > 0 || slot.KeepIfEmpty)
				{
					var container = slot.ContainerTemplate.Clone();
					container.Children = inner;
					nodes.Add(container);
				}
			}
			else
			{
				nodes.AddRange(slot.Items.MergedItems.Select(x => x.Clone()));
			}
		}
		return nodes;
	}

	/// <param name="path">The containers above these children, joined with '/', or "" at the top.</param>
	/// <param name="baseChildren">The base's children, or null if there is no base record.</param>
	/// <param name="layerChildren">Each mod's children, in load order.</param>
	/// <param name="merges">Receives a field merge per keyed child node id.</param>
	public static MergeChildPlan Create(string path, MergeKindRules rules, List<MergeChildNode> baseChildren, List<MergeRecordLayer> layers, List<List<MergeChildNode>> layerChildren, List<MergeFieldMerge> merges)
	{
		var plan = new MergeChildPlan();

		// Slot keys in first-seen order: "C|id" for containers, "I|id" for keyed children.
		var slotKeys = new List<string>();
		var sources = new List<List<MergeChildNode>>();
		if (baseChildren != null)
		{
			sources.Add(baseChildren);
		}
		sources.AddRange(layerChildren);
		foreach (var source in sources)
		{
			foreach (var node in source)
			{
				var slotKey = (MergeChildNodes.IsContainer(node, rules) ? "C|" : "I|") + node.Id;
				if (!slotKeys.Contains(slotKey))
				{
					slotKeys.Add(slotKey);
				}
			}
		}

		var itemSlotCount = slotKeys.Count(x => x.StartsWith("I|"));
		var containerCount = slotKeys.Count - itemSlotCount;

		foreach (var slotKey in slotKeys)
		{
			var nodeId = slotKey.Substring(2);
			var childPath = path == "" ? nodeId : $"{path}/{nodeId}";
			if (slotKey.StartsWith("C|"))
			{
				Func<MergeChildNode, bool> isMatch = x => x.Id == nodeId && MergeChildNodes.IsContainer(x, rules);
				var baseContainer = baseChildren?.FirstOrDefault(isMatch);
				var innerBase = baseChildren != null ? (baseContainer?.Children ?? new List<MergeChildNode>()) : null;
				var layerContainers = layerChildren.Select(x => x.FirstOrDefault(isMatch)).ToList();
				var innerLayers = layerContainers.Select(x => x?.Children ?? new List<MergeChildNode>()).ToList();
				plan._slots.Add(new Slot
				{
					NodeId = nodeId,
					ContainerTemplate = baseContainer ?? layerContainers.Last(x => x != null),
					Inner = Create(childPath, rules, innerBase, layers, innerLayers, merges),
					KeepIfEmpty = layerContainers[layerContainers.Count - 1] != null
				});
			}
			else
			{
				Func<MergeChildNode, bool> isMatch = x => x.Id == nodeId && !MergeChildNodes.IsContainer(x, rules);
				var name = path != "" && itemSlotCount == 1 && containerCount == 0 ? path : childPath;
				var noun = rules?.GetChildKey(nodeId)?.Noun;
				var baseItems = baseChildren?.Where(isMatch).ToList();
				var modItems = layerChildren.Select(x => x.Where(isMatch).ToList()).ToList();
				// Keyed children are a set unless the rules keep their order; children without a key keep theirs.
				var ordered = (rules != null && rules.IsOrderedChild(nodeId))
					|| (baseItems ?? new List<MergeChildNode>()).Concat(modItems.SelectMany(x => x)).Any(x => MergeChildNodes.GetKey(x, rules) == "");
				var merge = new MergeChildFieldMerge(name, !String.IsNullOrEmpty(noun) ? noun : $"{nodeId} nodes", rules, baseItems, layers, modItems, null, ordered);
				merges.Add(merge);
				plan._slots.Add(new Slot { NodeId = nodeId, Items = merge });
			}
		}
		return plan;
	}
}
