using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Matching and describing LSX child nodes when merging.
/// </summary>
public static class MergeChildNodes
{
	/// <summary>
	/// The value a child is matched by: its Key if set, otherwise the key attribute from the rules, otherwise "".
	/// </summary>
	public static string GetKey(MergeChildNode node, MergeKindRules rules)
	{
		if (!String.IsNullOrEmpty(node.Key))
		{
			return node.Key;
		}
		var rule = rules?.GetChildKey(node.Id);
		if (rule != null)
		{
			return NormalizeKey(node.Fields.FirstOrDefault(x => x.Name == rule.KeyAttribute)?.Value);
		}
		if (rules != null)
		{
			foreach (var attribute in rules.FallbackChildKeyAttributes)
			{
				var field = node.Fields.FirstOrDefault(x => x.Name == attribute);
				if (field != null)
				{
					return NormalizeKey(field.Value);
				}
			}
		}
		return "";
	}

	/// <summary>
	/// GUIDs are compared case-insensitively by the game, so keys are trimmed and lowercased (as the record readers do).
	/// </summary>
	public static string NormalizeKey(string value) => String.IsNullOrEmpty(value) ? "" : value.Trim().ToLowerInvariant();

	/// <summary>
	/// A child with no key and no attributes only groups other children (e.g. a Progression's SubClasses), so it's merged inside.
	/// </summary>
	public static bool IsContainer(MergeChildNode node, MergeKindRules rules) => node.Fields.Count == 0 && GetKey(node, rules) == "";

	/// <summary>
	/// The full content of a child as text, used to compare children: "SubClass{Object=...}".
	/// </summary>
	public static string GetSignature(MergeChildNode node)
	{
		var fields = String.Join(", ", node.Fields.Select(x => $"{x.Name}={x.Value}"));
		var signature = $"{node.Id}{{{fields}}}";
		if (node.Children.Count > 0)
		{
			signature += "[" + String.Join(", ", node.Children.Select(GetSignature)) + "]";
		}
		return signature;
	}

	/// <summary>
	/// The children in an order that doesn't depend on how the file happened to list them: grouped by node id, keyed children by key
	/// unless the rules keep their order (MergeKindRules.OrderedChildIds), unkeyed children in their own order. Two lists that mean
	/// the same to the game give the same order. The list isn't changed.
	/// </summary>
	public static List<MergeChildNode> GetCanonicalOrder(List<MergeChildNode> children, MergeKindRules rules)
	{
		return children
			.Select((node, index) => new { Node = node, Index = index, Key = rules != null && rules.IsOrderedChild(node.Id) ? "" : GetKey(node, rules) })
			.OrderBy(x => x.Node.Id, StringComparer.Ordinal)
			.ThenBy(x => x.Key, StringComparer.Ordinal)
			.ThenBy(x => x.Index)
			.Select(x => x.Node)
			.ToList();
	}

	/// <summary>
	/// Like GetSignature, but with attributes by name and children in canonical order (GetCanonicalOrder), so versions that only
	/// list things in a different order have the same signature.
	/// </summary>
	public static string GetCanonicalSignature(MergeChildNode node, MergeKindRules rules)
	{
		var fields = String.Join(", ", node.Fields.OrderBy(x => x.Name, StringComparer.Ordinal).Select(x => $"{x.Name}={x.Value}"));
		var signature = $"{node.Id}{{{fields}}}";
		if (node.Children.Count > 0)
		{
			signature += "[" + String.Join(", ", GetCanonicalOrder(node.Children, rules).Select(x => GetCanonicalSignature(x, rules))) + "]";
		}
		return signature;
	}

	/// <summary>
	/// A short description of a child for the UI: its key if that's all it holds, otherwise its signature.
	/// </summary>
	public static string GetDisplay(MergeChildNode node, MergeKindRules rules)
	{
		var key = GetKey(node, rules);
		if (key != "" && node.Children.Count == 0)
		{
			if (node.Fields.All(x => NormalizeKey(x.Value) == key))
			{
				return key;
			}
		}
		return GetSignature(node);
	}

	/// <summary>
	/// Children with the same node id and key are the same child; if their content differs they clash.
	/// </summary>
	public static string GetClashKey(MergeChildNode node, MergeKindRules rules)
	{
		var key = GetKey(node, rules);
		return key != "" ? $"{node.Id}|{key}" : null;
	}
}
