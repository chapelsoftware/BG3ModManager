using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// The default merge rules, and reading/writing them as JSON (Resources/MergeRules.json ships the same rules as CreateDefault).
/// </summary>
public static class MergeRulesLoader
{
	public const int CurrentVersion = 1;

	/// <summary>
	/// A placeholder until the Compatibility Framework's UUID is confirmed from its meta.lsx.
	/// </summary>
	public const string CompatibilityFrameworkUUID = "";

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
			Notes = "Applies other mods' list and progression changes at runtime. Its UUID is a placeholder until confirmed from its meta.lsx."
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

		var lists = new MergeKindRules { Kind = MergeRecordKind.List };
		lists.ListFields.Add(ListField("Spells", "spells"));
		lists.ListFields.Add(ListField("Passives", "passives"));
		lists.ListFields.Add(ListField("Skills", "skills"));
		lists.ListFields.Add(ListField("Abilities", "abilities"));
		lists.ListFields.Add(ListField("Items", "items"));
		lists.CooperativeFields.Add("MergedInto");
		rules.Kinds.Add(lists);

		var progression = new MergeKindRules { Kind = MergeRecordKind.Progression };
		progression.ListFields.Add(ListField("PassivesAdded", "passives"));
		progression.ListFields.Add(ListField("PassivesRemoved", "removed passives"));
		var boosts = ListField("Boosts", "boosts");
		boosts.FunctionClashKeys.Add(new MergeClashKeyRule { Function = "ActionResource", Args = new List<int> { 0, 2 } });
		progression.ListFields.Add(boosts);
		progression.ListFields.Add(ListField("Selectors", "choices", 0));
		progression.IdentityFields.Add("Level");
		progression.IdentityFields.Add("TableUUID");
		progression.ChildKeys.Add(ChildKey("SubClass", "Object", "subclasses"));
		rules.Kinds.Add(progression);

		var classDescription = new MergeKindRules { Kind = MergeRecordKind.ClassDescription };
		classDescription.ChildKeys.Add(ChildKey("Tags", "Object", "tags"));
		rules.Kinds.Add(classDescription);

		var feat = new MergeKindRules { Kind = MergeRecordKind.Feat };
		feat.ListFields.Add(ListField("PassivesAdded", "passives"));
		feat.ListFields.Add(ListField("Selectors", "choices", 0));
		rules.Kinds.Add(feat);

		rules.Kinds.Add(new MergeKindRules { Kind = MergeRecordKind.ActionResource });
		rules.Kinds.Add(new MergeKindRules { Kind = MergeRecordKind.LocaHandle });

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
			kind.ChildKeys ??= new List<MergeChildKeyRule>();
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
