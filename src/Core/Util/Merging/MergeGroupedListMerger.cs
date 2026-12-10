using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Merges a record whose children are ordered groups of entries (treasure subtables with their object lines, equipment groups with
/// their entries). Groups are matched by key, else by their own values plus position among groups with the same values.
/// Entries of a group that exists in the base are merged as a set; groups new in the mods are added, one field result for all of them.
/// </summary>
internal abstract class MergeGroupedListMerger : MergeRecordMerger
{
	private class Group
	{
		public MergeChildNode Template { get; set; }
		public bool BaseHadEntries { get; set; }
		public MergeChildFieldMerge Entries { get; set; }
	}

	private readonly List<Group> _groups = new List<Group>();
	private MergeChildFieldMerge _newGroups;

	/// <summary>
	/// How a group is named in field names, e.g. "Subtable".
	/// </summary>
	protected abstract string GroupName { get; }

	/// <summary>
	/// The field name for groups new in the mods, e.g. "Added subtables".
	/// </summary>
	protected abstract string NewGroupsName { get; }

	protected abstract string NewGroupsNoun { get; }
	protected abstract string EntryNoun { get; }

	/// <summary>
	/// Different entries with the same key clash, e.g. two drop lines for the same item with different chances. Null for none.
	/// </summary>
	protected virtual string GetEntryClashKey(MergeChildNode entry) => null;

	/// <summary>
	/// A mod's groups, as they apply on top of the base.
	/// </summary>
	protected virtual List<MergeChildNode> GetEffectiveGroups(MergeRecord baseRecord, MergeRecordLayer layer) => layer.Record.Children;

	public static string GetDescriptor(MergeChildNode group) => String.Join(", ", group.Fields.Select(x => x.Value));

	private static List<KeyValuePair<string, MergeChildNode>> GetKeyedGroups(List<MergeChildNode> groups)
	{
		var keyed = new List<KeyValuePair<string, MergeChildNode>>();
		var positions = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var group in groups)
		{
			var key = group.Key;
			if (String.IsNullOrEmpty(key))
			{
				var descriptor = $"{group.Id}({GetDescriptor(group)})";
				positions.TryGetValue(descriptor, out var position);
				positions[descriptor] = position + 1;
				key = $"{descriptor}#{position}";
			}
			keyed.Add(new KeyValuePair<string, MergeChildNode>(key, group));
		}
		return keyed;
	}

	protected override MergeChildPlan AddChildren(MergeRecord baseRecord, List<MergeRecordLayer> layers, List<MergeFieldMerge> merges)
	{
		_groups.Clear();
		_newGroups = null;

		var baseGroups = baseRecord != null ? GetKeyedGroups(baseRecord.Children) : new List<KeyValuePair<string, MergeChildNode>>();
		var layerGroups = layers.Select(x => GetKeyedGroups(GetEffectiveGroups(baseRecord, x))).ToList();
		var baseKeys = new HashSet<string>(baseGroups.Select(x => x.Key), StringComparer.Ordinal);

		for (var g = 0; g < baseGroups.Count; g++)
		{
			var key = baseGroups[g].Key;
			var baseGroup = baseGroups[g].Value;
			var modGroups = layerGroups.Select(x => x.FirstOrDefault(y => y.Key == key).Value).ToList();
			var modEntries = modGroups.Select(x => x?.Children ?? new List<MergeChildNode>()).ToList();
			var descriptor = GetDescriptor(baseGroup);
			var name = descriptor != "" ? $"{GroupName} {g + 1} ({descriptor})" : $"{GroupName} {g + 1}";
			var merge = new MergeChildFieldMerge(name, EntryNoun, KindRules, baseGroup.Children, layers, modEntries, GetEntryClashKey);
			merges.Add(merge);
			_groups.Add(new Group
			{
				Template = modGroups.LastOrDefault(x => x != null) ?? baseGroup,
				BaseHadEntries = baseGroup.Children.Count > 0,
				Entries = merge
			});
		}

		var newGroups = layerGroups.Select(x => x.Where(y => !baseKeys.Contains(y.Key)).Select(y => y.Value).ToList()).ToList();
		if (newGroups.Any(x => x.Count > 0))
		{
			var baseNew = baseRecord != null ? new List<MergeChildNode>() : null;
			_newGroups = new MergeChildFieldMerge(NewGroupsName, NewGroupsNoun, KindRules, baseNew, layers, newGroups, x => null);
			merges.Add(_newGroups);
		}
		return null;
	}

	protected override void ApplySpecialFields(MergeRecord merged, List<MergeFieldMerge> merges)
	{
		var children = new List<MergeChildNode>();
		foreach (var group in _groups)
		{
			var entries = group.Entries.MergedItems;
			if (entries.Count == 0 && group.BaseHadEntries)
			{
				continue;
			}
			var node = group.Template.Clone();
			node.Children = entries.Select(x => x.Clone()).ToList();
			children.Add(node);
		}
		if (_newGroups != null)
		{
			children.AddRange(_newGroups.MergedItems.Select(x => x.Clone()));
		}
		merged.Children = children;
	}

	protected MergeGroupedListMerger(MergeRules rules, MergeRecordKind kind) : base(rules, kind) { }
}
