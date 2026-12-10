using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The LSX tables the merge patch reads, and how their records and child nodes are keyed.
/// </summary>
public static class LsxTableRules
{
	public class Table
	{
		/// <summary>
		/// The LSX region id, e.g. "SpellLists".
		/// </summary>
		public string Region { get; set; }

		/// <summary>
		/// The id of the record nodes under the root, e.g. "SpellList".
		/// </summary>
		public string NodeId { get; set; }

		public MergeRecordKind Kind { get; set; }

		/// <summary>
		/// The folder under Public/&lt;Folder&gt;/ the table lives in, e.g. "Lists".
		/// </summary>
		public string Folder { get; set; }

		/// <summary>
		/// The file name the patch writes the table to, e.g. "SpellLists.lsx".
		/// </summary>
		public string FileName { get; set; }

		public override string ToString() => $"[Table] Region({Region}) NodeId({NodeId}) Kind({Kind})";
	}

	/// <summary>
	/// The attribute holding a record's key.
	/// </summary>
	public const string KeyAttribute = "UUID";

	/// <summary>
	/// Patch 8's additive list rows. A row with this attribute adds to another list instead of replacing it.
	/// </summary>
	public const string MergedIntoAttribute = "MergedInto";

	public static readonly IReadOnlyList<Table> Tables = new List<Table>
	{
		new Table { Region = "Progressions", NodeId = "Progression", Kind = MergeRecordKind.Progression, Folder = "Progressions", FileName = "Progressions.lsx" },
		new Table { Region = "SpellLists", NodeId = "SpellList", Kind = MergeRecordKind.List, Folder = "Lists", FileName = "SpellLists.lsx" },
		new Table { Region = "PassiveLists", NodeId = "PassiveList", Kind = MergeRecordKind.List, Folder = "Lists", FileName = "PassiveLists.lsx" },
		new Table { Region = "SkillLists", NodeId = "SkillList", Kind = MergeRecordKind.List, Folder = "Lists", FileName = "SkillLists.lsx" },
		new Table { Region = "AbilityLists", NodeId = "AbilityList", Kind = MergeRecordKind.List, Folder = "Lists", FileName = "AbilityLists.lsx" },
		new Table { Region = "EquipmentLists", NodeId = "EquipmentList", Kind = MergeRecordKind.List, Folder = "Lists", FileName = "EquipmentLists.lsx" },
		new Table { Region = "ClassDescriptions", NodeId = "ClassDescription", Kind = MergeRecordKind.ClassDescription, Folder = "ClassDescriptions", FileName = "ClassDescriptions.lsx" },
		new Table { Region = "Feats", NodeId = "Feat", Kind = MergeRecordKind.Feat, Folder = "Feats", FileName = "Feats.lsx" },
		new Table { Region = "ActionResourceDefinitions", NodeId = "ActionResourceDefinition", Kind = MergeRecordKind.ActionResource, Folder = "ActionResourceDefinitions", FileName = "ActionResourceDefinitions.lsx" },
	};

	/// <summary>
	/// Child node id -> the attribute its key comes from. Children not listed here use the first of
	/// FallbackChildKeyAttributes they have, or no key.
	/// </summary>
	public static readonly IReadOnlyDictionary<string, string> ChildKeyAttributes = new Dictionary<string, string>
	{
		// Progression -> SubClasses -> SubClass
		["SubClass"] = "Object",
		// ClassDescription -> Tags
		["Tags"] = "Object",
	};

	public static readonly string[] FallbackChildKeyAttributes = new string[] { "UUID", "Object", "MapKey" };

	public static Table GetTableByRegion(string region) => Tables.FirstOrDefault(x => x.Region == region);

	public static Table GetTableByNodeId(string nodeId) => Tables.FirstOrDefault(x => x.NodeId == nodeId);

	/// <summary>
	/// The table a record belongs to: by its region, else by its node id.
	/// </summary>
	public static Table GetTable(MergeRecord record)
	{
		return GetTableByRegion(record.Region) ?? GetTableByNodeId(record.Type);
	}

	public static string GetChildKey(MergeChildNode child)
	{
		if (ChildKeyAttributes.TryGetValue(child.Id, out var attribute))
		{
			return NormalizeKey(child.Fields.FirstOrDefault(x => x.Name == attribute)?.Value);
		}
		foreach (var name in FallbackChildKeyAttributes)
		{
			var field = child.Fields.FirstOrDefault(x => x.Name == name);
			if (field != null)
			{
				return NormalizeKey(field.Value);
			}
		}
		return "";
	}

	/// <summary>
	/// GUIDs are compared case-insensitively by the game, so keys are lowercased.
	/// </summary>
	public static string NormalizeKey(string value) => String.IsNullOrEmpty(value) ? "" : value.Trim().ToLowerInvariant();
}
