using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

/// <summary>
/// Builds hand-made merge inputs. Values are synthetic, in the shape of the game's data.
/// </summary>
internal static class MergeTestRecords
{
	public const string ModA = "mod-a-uuid";
	public const string ModB = "mod-b-uuid";
	public const string ModC = "mod-c-uuid";

	public static MergeField Field(string name, string value, string valueType = "") => new MergeField { Name = name, Value = value, ValueType = valueType };

	public static List<MergeField> Fields(params string[] namesAndValues)
	{
		var fields = new List<MergeField>();
		for (var i = 0; i + 1 < namesAndValues.Length; i += 2)
		{
			fields.Add(Field(namesAndValues[i], namesAndValues[i + 1]));
		}
		return fields;
	}

	public static MergeRecord Stats(string key, string type, string usingParent, params string[] namesAndValues)
	{
		return new MergeRecord
		{
			Kind = MergeRecordKind.StatsEntry,
			Key = key,
			Type = type,
			Using = usingParent ?? "",
			SourcePath = "Public/Test/Stats/Generated/Data/Weapon.txt",
			Fields = Fields(namesAndValues)
		};
	}

	public static MergeRecord Node(MergeRecordKind kind, string key, string type, string[] namesAndValues, params MergeChildNode[] children)
	{
		return new MergeRecord
		{
			Kind = kind,
			Key = key,
			Type = type,
			Region = type + "s",
			SourcePath = $"Public/Test/{type}s/{type}s.lsx",
			Fields = Fields(namesAndValues),
			Children = children.ToList()
		};
	}

	public static MergeChildNode Child(string id, string[] namesAndValues, params MergeChildNode[] children)
	{
		return new MergeChildNode
		{
			Id = id,
			Fields = Fields(namesAndValues),
			Children = children.ToList()
		};
	}

	public static MergeChildNode SubClass(string guid) => Child("SubClass", new[] { "Object", guid });

	public static MergeChildNode SubClasses(params string[] guids) => Child("SubClasses", Array.Empty<string>(), guids.Select(SubClass).ToArray());

	public static MergeRecord Progression(string key, string level, string[] namesAndValues, params MergeChildNode[] children)
	{
		var fields = new List<string> { "Level", level, "Name", "Barbarian", "TableUUID", "table-1", "UUID", key };
		fields.AddRange(namesAndValues);
		return Node(MergeRecordKind.Progression, key, "Progression", fields.ToArray(), children);
	}

	public static MergeRecord Loca(string handle, string text, string version)
	{
		var record = new MergeRecord { Kind = MergeRecordKind.LocaHandle, Key = handle, SourcePath = "Localization/English/test.loca" };
		if (text != null)
		{
			record.Fields.Add(Field("Text", text));
		}
		if (version != null)
		{
			record.Fields.Add(Field("Version", version));
		}
		return record;
	}

	public static MergeRecordLayer Layer(string modUUID, string modName, MergeRecord record) => new MergeRecordLayer { ModUUID = modUUID, ModName = modName, Record = record };

	public static MergeRecordLayer A(MergeRecord record) => Layer(ModA, "Mod A", record);
	public static MergeRecordLayer B(MergeRecord record) => Layer(ModB, "Mod B", record);
	public static MergeRecordLayer C(MergeRecord record) => Layer(ModC, "Mod C", record);

	public static MergeRecordResult Merge(MergeRecord baseRecord, params MergeRecordLayer[] layers)
	{
		return new MergeEngine().Merge(baseRecord, layers);
	}

	public static MergeFieldResult GetField(this MergeRecordResult result, string name)
	{
		var field = result.Fields.FirstOrDefault(x => x.Name == name);
		Assert.NotNull(field);
		return field;
	}
}
