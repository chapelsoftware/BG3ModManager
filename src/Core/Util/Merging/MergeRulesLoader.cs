using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The default merge rules, and reading/writing them as JSON. The GUI ships Resources/MergeRules.json
/// (DivinityApp.PATH_RESOURCES / DivinityApp.PATH_MERGE_RULES, copied to the output by GUI.csproj's Resources\*.json item)
/// with the same rules as CreateDefault.
/// </summary>
public static class MergeRulesLoader
{
	public const int CurrentVersion = 1;

	/// <summary>
	/// The Compatibility Framework's UUID, from its meta.lsx in the BG3-Community-Library-Team/BG3-Compatibility-Framework repository.
	/// </summary>
	public const string CompatibilityFrameworkUUID = "67fbbd53-7c7d-4cfa-9409-6d737b4d92a9";

	/// <summary>
	/// The attribute Larian's toolkit stamps on LSX records with the editor version that saved them. Every base game RootTemplate
	/// has it, and a mod that re-saves a template with a newer toolkit changes only this.
	/// </summary>
	public const string OriginalFileVersionField = "_OriginalFileVersion_";

	private static readonly JsonSerializerOptions _jsonOptions = CreateJsonOptions();

	private static JsonSerializerOptions CreateJsonOptions()
	{
		var options = new JsonSerializerOptions
		{
			WriteIndented = true,
			ReadCommentHandling = JsonCommentHandling.Skip,
			AllowTrailingCommas = true
		};
		options.Converters.Add(new JsonStringEnumConverter());
		return options;
	}

	private static MergeListFieldRule ListField(string name, string noun, params int[] clashKeyArgs)
	{
		return new MergeListFieldRule { Name = name, Noun = noun, ClashKeyArgs = clashKeyArgs.ToList() };
	}

	private static MergeFieldLabel Label(string name, string label)
	{
		return new MergeFieldLabel { Name = name, Label = label };
	}

	/// <summary>
	/// The rules for an LSX record kind, with the toolkit's file metadata ignored.
	/// </summary>
	private static MergeKindRules LsxKind(MergeRecordKind kind)
	{
		var rules = new MergeKindRules { Kind = kind };
		rules.MetadataFields.Add(OriginalFileVersionField);
		return rules;
	}

	private static MergeChildKeyRule ChildKey(string nodeId, string keyAttribute, string noun)
	{
		return new MergeChildKeyRule { NodeId = nodeId, KeyAttribute = keyAttribute, Noun = noun };
	}

	/// <summary>
	/// The built-in rules. Only fields holding plain names separated by ';' are lists for stats; functors, conditions,
	/// formulas, costs and stats Boosts (which can hold IF(...) conditions) are compared as whole values.
	/// Progression and Feat Boosts/Selectors are lists of opaque function-call items.
	/// </summary>
	public static MergeRules CreateDefault()
	{
		var rules = new MergeRules
		{
			Version = CurrentVersion,
			LocaTextField = "Text",
			LocaVersionField = "Version"
		};

		rules.CooperativeMods.Add(new MergeCooperativeMod
		{
			UUID = CompatibilityFrameworkUUID,
			Name = "Compatibility Framework",
			LoadAfterPatch = true,
			Notes = "Applies list and progression changes from other mods at runtime."
		});
		rules.CooperativeConfigPaths.Add("Mods/*/ScriptExtender/CompatibilityFrameworkConfig.json");
		rules.CooperativeConfigPaths.Add("Mods/*/ScriptExtender/CompatibilityFrameworkConfig.yaml");
		rules.CooperativeConfigPaths.Add("Mods/*/ScriptExtender/CompatibilityFrameworkConfig.yml");

		var stats = new MergeKindRules { Kind = MergeRecordKind.StatsEntry };
		stats.ListFields.Add(ListField("Passives", "passives"));
		stats.ListFields.Add(ListField("PassivesOnEquip", "passives"));
		stats.ListFields.Add(ListField("PassivesMainHand", "passives"));
		stats.ListFields.Add(ListField("PassivesOffHand", "passives"));
		stats.ListFields.Add(ListField("StatusOnEquip", "statuses"));
		stats.ListFields.Add(ListField("ContainerSpells", "spells"));
		stats.ListFields.Add(ListField("PersonalStatusImmunities", "status immunities"));
		stats.ListFields.Add(ListField("StatusGroups", "status groups"));
		stats.ListFields.Add(ListField("SpellFlags", "spell flags"));
		stats.ListFields.Add(ListField("StatusPropertyFlags", "status flags"));
		stats.ListFields.Add(ListField("Flags", "flags"));
		stats.ListFields.Add(ListField("Weapon Properties", "weapon properties"));
		stats.ListFields.Add(ListField("Proficiency Group", "proficiencies"));
		stats.ListFields.Add(ListField("RemoveEvents", "remove events"));
		rules.Kinds.Add(stats);

		var lists = LsxKind(MergeRecordKind.List);
		lists.ListFields.Add(ListField("Spells", "spells"));
		lists.ListFields.Add(ListField("Passives", "passives"));
		lists.ListFields.Add(ListField("Skills", "skills"));
		lists.ListFields.Add(ListField("Abilities", "abilities"));
		lists.ListFields.Add(ListField("Items", "items"));
		lists.CooperativeFields.Add("MergedInto");
		rules.Kinds.Add(lists);

		var progression = LsxKind(MergeRecordKind.Progression);
		progression.ListFields.Add(ListField("PassivesAdded", "passives"));
		progression.ListFields.Add(ListField("PassivesRemoved", "removed passives"));
		var boosts = ListField("Boosts", "boosts");
		boosts.FunctionClashKeys.Add(new MergeClashKeyRule { Function = "ActionResource", Args = new List<int> { 0, 2 } });
		progression.ListFields.Add(boosts);
		progression.ListFields.Add(ListField("Selectors", "choices", 0));
		progression.IdentityFields.Add("Level");
		progression.IdentityFields.Add("TableUUID");
		progression.ChildKeys.Add(ChildKey("SubClass", "Object", "subclasses"));
		// Subclasses are listed in this order when choosing one.
		progression.OrderedChildIds.Add("SubClass");
		rules.Kinds.Add(progression);

		var classDescription = LsxKind(MergeRecordKind.ClassDescription);
		classDescription.ChildKeys.Add(ChildKey("Tags", "Object", "tags"));
		rules.Kinds.Add(classDescription);

		var feat = LsxKind(MergeRecordKind.Feat);
		feat.ListFields.Add(ListField("PassivesAdded", "passives"));
		feat.ListFields.Add(ListField("Selectors", "choices", 0));
		rules.Kinds.Add(feat);

		rules.Kinds.Add(LsxKind(MergeRecordKind.ActionResource));
		rules.Kinds.Add(new MergeKindRules { Kind = MergeRecordKind.LocaHandle });

		// Top-level attributes 3-way; each top-level child compared as a whole subtree.
		var rootTemplate = LsxKind(MergeRecordKind.RootTemplate);
		rootTemplate.FallbackChildKeyAttributes.AddRange(new[] { "UUID", "MapKey", "Object" });
		// Keyed children whose order may mean something: index lists (Object 1, 2, 3...), tile grids and attached scripts.
		// Everything else keyed (tags, statuses, map entries, treasure tables, prefab children...) is a set.
		rootTemplate.OrderedChildIds.AddRange(new[] { "Index", "tile", "Script" });
		rootTemplate.Labels.Add(Label("VisualTemplate", "appearance"));
		rootTemplate.Labels.Add(Label("CharacterVisualResourceID", "appearance"));
		rootTemplate.Labels.Add(Label("PhysicsTemplate", "physics"));
		rootTemplate.Labels.Add(Label("Icon", "icon"));
		rootTemplate.Labels.Add(Label("DisplayName", "name"));
		rootTemplate.Labels.Add(Label("Description", "description"));
		rootTemplate.Labels.Add(Label("Stats", "stats entry"));
		rootTemplate.Labels.Add(Label("Equipment", "equipment"));
		rootTemplate.Labels.Add(Label("SpellSet", "spells"));
		rootTemplate.Labels.Add(Label("Race", "race"));
		rootTemplate.Labels.Add(Label("Title", "title"));
		rootTemplate.Labels.Add(Label("Tags", "tags"));
		rootTemplate.Labels.Add(Label("InventoryList", "inventory"));
		rootTemplate.Labels.Add(Label("Treasures", "loot"));
		rootTemplate.Labels.Add(Label("TradeTreasures", "trade goods"));
		rootTemplate.Labels.Add(Label("SkillList", "spells"));
		rootTemplate.Labels.Add(Label("StatusList", "statuses"));
		rootTemplate.Labels.Add(Label("Scripts", "scripts"));
		rootTemplate.Labels.Add(Label("OnUsePeaceActions", "use actions"));
		rootTemplate.Labels.Add(Label("OnDestroyActions", "destroy actions"));
		rootTemplate.Labels.Add(Label("ExcludeInDifficulty", "difficulty exclusions"));
		rootTemplate.Labels.Add(Label("OnlyInDifficulty", "difficulty restrictions"));
		rootTemplate.Labels.Add(Label("Visual", "appearance"));
		rootTemplate.Labels.Add(Label("GameMaster", "game master settings"));
		rules.Kinds.Add(rootTemplate);

		// Attributes 3-way; children (Tags, colours, Visuals, Gods...) merged as sets by their Object GUID.
		var race = LsxKind(MergeRecordKind.Race);
		race.CooperativeFields.Add("MergedInto");
		race.FallbackChildKeyAttributes.AddRange(new[] { "Object", "UUID" });
		race.ChildKeys.Add(ChildKey("Tags", "Object", "tags"));
		race.ChildKeys.Add(ChildKey("EyeColors", "Object", "eye colours"));
		race.ChildKeys.Add(ChildKey("HairColors", "Object", "hair colours"));
		race.ChildKeys.Add(ChildKey("SkinColors", "Object", "skin colours"));
		race.ChildKeys.Add(ChildKey("TattooColors", "Object", "tattoo colours"));
		race.ChildKeys.Add(ChildKey("MakeupColors", "Object", "make-up colours"));
		race.ChildKeys.Add(ChildKey("LipsMakeupColors", "Object", "lip colours"));
		race.ChildKeys.Add(ChildKey("HairHighlightColors", "Object", "hair highlight colours"));
		race.ChildKeys.Add(ChildKey("HairGrayingColors", "Object", "hair greying colours"));
		race.ChildKeys.Add(ChildKey("HornColors", "Object", "horn colours"));
		race.ChildKeys.Add(ChildKey("HornTipColors", "Object", "horn tip colours"));
		race.ChildKeys.Add(ChildKey("Visuals", "Object", "visuals"));
		race.ChildKeys.Add(ChildKey("Gods", "Object", "gods"));
		race.ChildKeys.Add(ChildKey("ExcludedGods", "Object", "excluded gods"));
		// Character creation shows colours, visuals and gods in file order; only Tags are a plain set.
		race.OrderedChildIds.AddRange(race.ChildKeys.Select(x => x.NodeId).Where(x => x != "Tags"));
		rules.Kinds.Add(race);

		var treasureTable = new MergeKindRules { Kind = MergeRecordKind.TreasureTable, AppendFlagField = "CanMerge" };
		rules.Kinds.Add(treasureTable);

		rules.Kinds.Add(new MergeKindRules { Kind = MergeRecordKind.Equipment });
		rules.Kinds.Add(new MergeKindRules { Kind = MergeRecordKind.ItemCombo });

		return rules;
	}

	public static string ToJson(MergeRules rules) => JsonSerializer.Serialize(rules, _jsonOptions);

	public static MergeRules FromJson(string json)
	{
		var rules = JsonSerializer.Deserialize<MergeRules>(json, _jsonOptions) ?? new MergeRules();
		Normalize(rules);
		return rules;
	}

	/// <summary>
	/// Replaces lists missing from the JSON with empty ones.
	/// </summary>
	private static void Normalize(MergeRules rules)
	{
		rules.CooperativeMods ??= new List<MergeCooperativeMod>();
		rules.CooperativeConfigPaths ??= new List<string>();
		rules.Kinds ??= new List<MergeKindRules>();
		rules.LocaTextField ??= "Text";
		rules.LocaVersionField ??= "Version";
		foreach (var kind in rules.Kinds)
		{
			kind.ListFields ??= new List<MergeListFieldRule>();
			kind.IdentityFields ??= new List<string>();
			kind.CooperativeFields ??= new List<string>();
			kind.MetadataFields ??= new List<string>();
			kind.ChildKeys ??= new List<MergeChildKeyRule>();
			kind.FallbackChildKeyAttributes ??= new List<string>();
			kind.OrderedChildIds ??= new List<string>();
			kind.AppendFlagField ??= "";
			kind.Labels ??= new List<MergeFieldLabel>();
			foreach (var field in kind.ListFields)
			{
				field.ClashKeyArgs ??= new List<int>();
				field.FunctionClashKeys ??= new List<MergeClashKeyRule>();
			}
		}
	}

	/// <summary>
	/// Loads rules from a JSON file, or returns the defaults if the file is missing or can't be read.
	/// </summary>
	public static MergeRules Load(string path)
	{
		try
		{
			if (!String.IsNullOrEmpty(path) && File.Exists(path))
			{
				return FromJson(File.ReadAllText(path));
			}
		}
		catch (JsonException)
		{
		}
		return CreateDefault();
	}

	public static void Save(string path, MergeRules rules)
	{
		File.WriteAllText(path, ToJson(rules), new UTF8Encoding(true));
	}

	/// <summary>
	/// A hash of the rules, for marking the patch out of date when the rules change.
	/// </summary>
	public static string ComputeHash(MergeRules rules) => MergeTextUtils.ComputeSha256(ToJson(rules));
}
