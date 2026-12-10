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
		/// A name ending in ".lsf.lsx" is stored in the pak as binary .lsf (see IMergePatchWriter).
		/// </summary>
		public string FileName { get; set; }

		/// <summary>
		/// The attribute holding a record's key.
		/// </summary>
		public string KeyAttribute { get; set; }

		/// <summary>
		/// The id of the region's root node.
		/// </summary>
		public string RootNodeId { get; set; }

		/// <summary>
		/// The LSX version the patch writes the table with.
		/// </summary>
		public string Version { get; set; }

		/// <summary>
		/// LSLib's lslib_meta value for the version element, or null to leave it out (as Larian's .lsx files do).
		/// </summary>
		public string LslibMeta { get; set; }

		public override string ToString() => $"[Table] Region({Region}) NodeId({NodeId}) Kind({Kind})";

		public Table()
		{
			KeyAttribute = "UUID";
			RootNodeId = "root";
			Version = LsxRecordWriter.DefaultVersion;
		}
	}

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
		new Table { Region = "Races", NodeId = "Race", Kind = MergeRecordKind.Race, Folder = "Races", FileName = "Races.lsx" },
		// Mods ship RootTemplates as LSF, converted by LSLib; the patch does the same, with LSLib's layout settings.
		new Table
		{
			Region = "Templates", NodeId = "GameObjects", Kind = MergeRecordKind.RootTemplate, Folder = "RootTemplates", FileName = "_merged.lsf.lsx",
			KeyAttribute = "MapKey", RootNodeId = "Templates", Version = "4.0.9.328", LslibMeta = "v1,bswap_guids"
		},
	};

	/// <summary>
	/// The record kinds read from LSX.
	/// </summary>
	public static bool IsLsxKind(MergeRecordKind kind) => Tables.Any(x => x.Kind == kind);

	/// <summary>
	/// Child node id -> the attribute its key comes from. Children not listed here use the first of
	/// FallbackChildKeyAttributes they have, or no key.
	/// </summary>
	public static readonly IReadOnlyDictionary<string, string> ChildKeyAttributes = new Dictionary<string, string>
	{
		// Progression -> SubClasses -> SubClass
		["SubClass"] = "Object",
		// ClassDescription -> Tags, Race -> Tags
		["Tags"] = "Object",
		// RootTemplates map entries, e.g. <node id="Object" key="MapKey">
		["Object"] = "MapKey",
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
