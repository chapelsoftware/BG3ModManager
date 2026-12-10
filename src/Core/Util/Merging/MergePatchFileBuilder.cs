using DivinityModManager.Models.Merging;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Turns the merged records into the files of the merge patch mod (path inside the pak -> text), ready for
/// IMergePatchWriter:
/// <list type="bullet">
/// <item>Mods/&lt;Folder&gt;/meta.lsx</item>
/// <item>Mods/&lt;Folder&gt;/BG3MM_MergePatch.json (the manifest)</item>
/// <item>Public/&lt;Folder&gt;/Stats/Generated/Data/&lt;file name of the record's SourcePath&gt;.txt</item>
/// <item>Public/&lt;Folder&gt;/Stats/Generated/TreasureTable.txt, Equipment.txt and ItemCombos.txt</item>
/// <item>Public/&lt;Folder&gt;/&lt;Table folder&gt;/&lt;Table&gt;.lsx, e.g. Lists/SpellLists.lsx and Races/Races.lsx</item>
/// <item>Public/&lt;Folder&gt;/RootTemplates/_merged.lsf.lsx, which IMergePatchWriter stores as binary _merged.lsf</item>
/// <item>Localization/English/zzzz_BG3MM_MergedPatch.loca.xml</item>
/// </list>
/// The same input always gives the same output, byte for byte: records are sorted by key and files by path.
/// Nothing is ever written under a base game folder, since the game loads those even when the mod is disabled.
/// </summary>
public static class MergePatchFileBuilder
{
	public const string ManifestFileName = "BG3MM_MergePatch.json";
	public const string LocaPath = "Localization/English/zzzz_BG3MM_MergedPatch.loca.xml";

	/// <summary>
	/// Used for stats records with no SourcePath.
	/// </summary>
	public const string DefaultStatsFileName = "BG3MM_Merged.txt";

	/// <summary>
	/// The version meta.lsx is written with, as in mods made with the current toolkit.
	/// </summary>
	public const string MetaVersion = "4.8.0.200";

	/// <summary>
	/// The folders of the game's own modules. A pak with files under these is loaded even when disabled.
	/// </summary>
	public static readonly string[] BaseGameFolders = new string[]
	{
		"Shared", "SharedDev", "Gustav", "GustavDev", "GustavX", "Honour", "HonourX", "PhotoMode", "ModBrowser",
		"MainUI", "Game", "Engine", "Story",
	};

	public static bool IsBaseGameFolder(string folder) => BaseGameFolders.Contains(folder, StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Builds the patch files. Records with the same Id are written once, the last one winning.
	/// </summary>
	public static Dictionary<string, string> Build(MergePatchIdentity identity, IEnumerable<MergeRecord> records, MergePatchManifest manifest)
	{
		Validate(identity);
		manifest ??= new MergePatchManifest();

		var unique = new Dictionary<string, MergeRecord>();
		foreach (var record in records.Where(x => x != null))
		{
			unique[record.Id] = record;
		}

		var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
		var folder = identity.Folder;

		foreach (var group in unique.Values.Where(x => x.Kind == MergeRecordKind.StatsEntry).GroupBy(GetStatsFileName, StringComparer.OrdinalIgnoreCase))
		{
			// Several contenders' files may differ only in case; use one spelling.
			var fileName = group.Select(GetStatsFileName).OrderBy(x => x, StringComparer.Ordinal).First();
			files[$"Public/{folder}/Stats/Generated/Data/{fileName}"] = StatsTxtWriter.Write(OrderStats(group));
		}

		var treasureTables = SortByKey(unique.Values.Where(x => x.Kind == MergeRecordKind.TreasureTable)).Select(WithoutCanMerge).ToList();
		if (treasureTables.Count > 0)
		{
			files[$"Public/{folder}/Stats/Generated/TreasureTable.txt"] = TreasureTableWriter.Write(treasureTables);
		}

		var equipment = SortByKey(unique.Values.Where(x => x.Kind == MergeRecordKind.Equipment));
		if (equipment.Count > 0)
		{
			files[$"Public/{folder}/Stats/Generated/Equipment.txt"] = EquipmentTxtWriter.Write(equipment);
		}

		var itemCombos = SortByKey(unique.Values.Where(x => x.Kind == MergeRecordKind.ItemCombo));
		if (itemCombos.Count > 0)
		{
			files[$"Public/{folder}/Stats/Generated/ItemCombos.txt"] = ItemCombosTxtWriter.Write(itemCombos);
		}

		var lsxRecords = unique.Values.Where(x => LsxTableRules.IsLsxKind(x.Kind));
		foreach (var group in lsxRecords.GroupBy(x => LsxTableRules.GetTable(x)))
		{
			var table = group.Key;
			if (table == null)
			{
				throw new ArgumentException($"Records of an unsupported LSX table: {String.Join(", ", group.Select(x => x.Id))}");
			}
			files[$"Public/{folder}/{table.Folder}/{table.FileName}"] = LsxRecordWriter.Write(table, SortByKey(group));
		}

		var loca = unique.Values.Where(x => x.Kind == MergeRecordKind.LocaHandle).OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
		if (loca.Count > 0)
		{
			files[LocaPath] = LocaRecordWriter.Write(loca);
		}

		files[$"Mods/{folder}/meta.lsx"] = BuildMeta(identity);
		files[$"Mods/{folder}/{ManifestFileName}"] = BuildManifest(identity, manifest, files.Keys.ToList());

		foreach (var path in files.Keys)
		{
			if (!IsAllowedPath(path, folder))
			{
				throw new InvalidOperationException($"The merge patch can't write to '{path}'.");
			}
		}

		var result = new Dictionary<string, string>();
		foreach (var kvp in files)
		{
			result.Add(kvp.Key, kvp.Value);
		}
		return result;
	}

	private static List<MergeRecord> SortByKey(IEnumerable<MergeRecord> records) => records.OrderBy(x => x.Key, StringComparer.Ordinal).ToList();

	/// <summary>
	/// The patch's treasure tables are full, merged tables, so they must replace the table rather than append to it.
	/// </summary>
	private static MergeRecord WithoutCanMerge(MergeRecord record)
	{
		if (record.GetField(TreasureTableReader.CanMergeField) == null)
		{
			return record;
		}
		var copy = record.Clone();
		copy.Fields.RemoveAll(x => x.Name == TreasureTableReader.CanMergeField);
		return copy;
	}

	private static void Validate(MergePatchIdentity identity)
	{
		if (identity == null)
		{
			throw new ArgumentNullException(nameof(identity));
		}
		if (String.IsNullOrEmpty(identity.UUID))
		{
			throw new ArgumentException("The merge patch needs a UUID.", nameof(identity));
		}
		var folder = identity.Folder;
		if (String.IsNullOrEmpty(folder) || folder.IndexOfAny(new char[] { '/', '\\', ':' }) >= 0 || folder == "." || folder == ".." || folder.Trim() != folder)
		{
			throw new ArgumentException($"Invalid merge patch folder '{folder}'.", nameof(identity));
		}
		if (IsBaseGameFolder(folder))
		{
			throw new ArgumentException($"The merge patch can't use the base game folder '{folder}'.", nameof(identity));
		}
	}

	private static bool IsAllowedPath(string path, string folder)
	{
		return path.StartsWith($"Mods/{folder}/", StringComparison.Ordinal)
			|| path.StartsWith($"Public/{folder}/", StringComparison.Ordinal)
			|| path == LocaPath;
	}

	private static string GetStatsFileName(MergeRecord record)
	{
		var path = MergeRecordExtractor.NormalizePath(record.SourcePath);
		var name = path.Substring(path.LastIndexOf('/') + 1);
		if (String.IsNullOrEmpty(name) || !name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
		{
			return DefaultStatsFileName;
		}
		return name;
	}

	/// <summary>
	/// Sorts by key, but writes an entry's using parent before it when the parent is in the same file.
	/// </summary>
	private static List<MergeRecord> OrderStats(IEnumerable<MergeRecord> records)
	{
		var sorted = records.OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
		var byKey = sorted.ToDictionary(x => x.Key, StringComparer.Ordinal);
		var visited = new HashSet<string>(StringComparer.Ordinal);
		var result = new List<MergeRecord>();

		void Visit(MergeRecord record)
		{
			if (!visited.Add(record.Key))
			{
				return;
			}
			if (!String.IsNullOrEmpty(record.Using) && byKey.TryGetValue(record.Using, out var parent))
			{
				Visit(parent);
			}
			result.Add(record);
		}

		foreach (var record in sorted)
		{
			Visit(record);
		}
		return result;
	}

	public static string BuildMeta(MergePatchIdentity identity)
	{
		var dependencies = new List<MergePatchDependency>();
		var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { identity.UUID };
		if (identity.BaseDependency != null && added.Add(identity.BaseDependency.UUID))
		{
			dependencies.Add(identity.BaseDependency);
		}
		foreach (var dependency in identity.Dependencies.Where(x => x != null && !String.IsNullOrEmpty(x.UUID)))
		{
			if (added.Add(dependency.UUID))
			{
				dependencies.Add(dependency);
			}
		}

		var dependenciesNode = new MergeChildNode { Id = "Dependencies" };
		foreach (var dependency in dependencies)
		{
			dependenciesNode.Children.Add(new MergeChildNode
			{
				Id = "ModuleShortDesc",
				Fields = new List<MergeField>
				{
					Field("Folder", "LSString", dependency.Folder),
					Field("MD5", "LSString", dependency.MD5),
					Field("Name", "LSString", dependency.Name),
					Field("PublishHandle", "uint64", "0"),
					Field("UUID", "guid", dependency.UUID),
					Field("Version64", "int64", dependency.Version64.ToString(System.Globalization.CultureInfo.InvariantCulture)),
				}
			});
		}

		var version = identity.Version64.ToString(System.Globalization.CultureInfo.InvariantCulture);
		var moduleInfo = new MergeChildNode
		{
			Id = "ModuleInfo",
			Fields = new List<MergeField>
			{
				Field("Author", "LSString", identity.Author),
				Field("CharacterCreationLevelName", "FixedString", ""),
				Field("Description", "LSString", identity.Description),
				Field("FileSize", "uint64", "0"),
				Field("Folder", "LSString", identity.Folder),
				Field("LobbyLevelName", "FixedString", ""),
				Field("MD5", "LSString", ""),
				Field("MenuLevelName", "FixedString", ""),
				Field("Name", "LSString", identity.Name),
				Field("NumPlayers", "uint8", "4"),
				Field("PhotoBooth", "FixedString", ""),
				Field("PublishHandle", "uint64", "0"),
				Field("StartupLevelName", "FixedString", ""),
				Field("UUID", "FixedString", identity.UUID),
				Field("Version64", "int64", version),
			},
			Children = new List<MergeChildNode>
			{
				new MergeChildNode { Id = "PublishVersion", Fields = new List<MergeField> { Field("Version64", "int64", version) } },
				new MergeChildNode { Id = "Scripts" },
			}
		};

		var rootChildren = new List<MergeChildNode>
		{
			new MergeChildNode { Id = "Conflicts" },
			dependenciesNode,
			moduleInfo
		};
		return LsxRecordWriter.WriteDocument("Config", rootChildren, MetaVersion);
	}

	private static MergeField Field(string name, string type, string value) => new MergeField { Name = name, ValueType = type, Value = value ?? "" };

	/// <summary>
	/// The manifest JSON, with LF line endings on every platform.
	/// </summary>
	public static string BuildManifest(MergePatchIdentity identity, MergePatchManifest manifest, IEnumerable<string> files)
	{
		using var stream = new MemoryStream();
		using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
		{
			writer.WriteStartObject();
			writer.WriteString("GeneratorVersion", manifest.GeneratorVersion ?? "");
			writer.WriteString("PatchUUID", identity.UUID);
			writer.WriteString("PatchFolder", identity.Folder);
			writer.WriteNumber("Version64", identity.Version64);
			writer.WriteString("OrderHash", manifest.OrderHash ?? "");
			writer.WriteStartArray("Inputs");
			foreach (var input in manifest.Inputs.Where(x => x != null))
			{
				writer.WriteStartObject();
				writer.WriteString("ModUUID", input.ModUUID ?? "");
				writer.WriteString("ModName", input.ModName ?? "");
				writer.WriteNumber("Version64", input.Version64);
				writer.WriteString("Fingerprint", input.Fingerprint ?? "");
				writer.WriteEndObject();
			}
			writer.WriteEndArray();
			writer.WriteStartArray("Files");
			foreach (var file in files.OrderBy(x => x, StringComparer.Ordinal))
			{
				writer.WriteStringValue(file);
			}
			writer.WriteEndArray();
			writer.WriteEndObject();
		}
		// Indented output uses the platform's line ending in .NET 8. Strings never contain a raw line break (they're escaped).
		return Encoding.UTF8.GetString(stream.ToArray()).Replace("\r\n", "\n") + "\n";
	}

	/// <summary>
	/// A hash of the mods' UUIDs in order: lowercase hex SHA-256 of the UUIDs joined by newlines.
	/// </summary>
	public static string ComputeOrderHash(IEnumerable<string> modUUIDs)
	{
		var text = String.Join("\n", modUUIDs.Select(x => x ?? ""));
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
	}
}
