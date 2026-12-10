using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using System.Text.Json;
using System.Xml.Linq;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class MergePatchFileBuilderTests
{
	private const string Folder = "BG3MM_MergedPatch_0123abcd";

	private static MergePatchIdentity Identity()
	{
		return new MergePatchIdentity
		{
			UUID = "0123abcd-0000-0000-0000-000000000000",
			Folder = Folder,
			Version64 = 36028797018963969,
			Dependencies = new List<MergePatchDependency>
			{
				new MergePatchDependency { UUID = "a-uuid", Folder = "ModA", Name = "Mod A & Co", Version64 = 1 },
				new MergePatchDependency { UUID = "b-uuid", Folder = "ModB", Name = "Mod B", Version64 = 2 },
				new MergePatchDependency { UUID = "A-UUID", Folder = "ModA", Name = "Duplicate", Version64 = 1 },
			}
		};
	}

	private static MergePatchManifest Manifest()
	{
		return new MergePatchManifest
		{
			GeneratorVersion = "1.0.0",
			OrderHash = MergePatchFileBuilder.ComputeOrderHash(new[] { "a-uuid", "b-uuid" }),
			Inputs = new List<MergePatchInput>
			{
				new MergePatchInput { ModUUID = MergeRecordLayer.BaseGameUUID, ModName = "Base game", Fingerprint = "base" },
				new MergePatchInput { ModUUID = "a-uuid", ModName = "Mod A", Version64 = 1, Fingerprint = "fa" },
			}
		};
	}

	private static MergeRecord Stat(string name, string usingName, string sourcePath)
	{
		var record = new MergeRecord { Kind = MergeRecordKind.StatsEntry, Key = name, Type = "PassiveData", Using = usingName ?? "", SourcePath = sourcePath };
		record.Fields.Add(new MergeField { Name = "Boosts", Value = name });
		return record;
	}

	private static List<MergeRecord> Records()
	{
		var records = new List<MergeRecord>
		{
			Stat("Zed", null, "Public/ModA/Stats/Generated/Data/Passive.txt"),
			Stat("Child", "Parent", "Public/ModB/Stats/Generated/Data/Passive.txt"),
			Stat("Parent", null, "Public/ModA/Stats/Generated/Data/passive.txt"),
			Stat("Sword", null, "Public/ModB/Stats/Generated/Data/Weapon.txt"),
			Stat("NoSource", null, ""),
		};
		records.AddRange(LsxRecordReader.Read(LsxRecordTests.Progressions, "Public/ModA/Progressions/Progressions.lsx"));
		records.AddRange(LsxRecordReader.Read(MergeRecordExtractorTests.SpellListsWithMergedInto, "Public/ModA/Lists/SpellLists.lsx").Take(1));
		records.AddRange(LsxRecordReader.Read(LsxRecordTests.ClassDescriptions, "Public/ModA/ClassDescriptions/ClassDescriptions.lsx"));
		records.AddRange(LocaRecordReader.Read(LocaRecordTests.Loca, "Localization/English/a.loca"));
		return records;
	}

	[Fact]
	public void Build_WritesExpectedFiles()
	{
		var files = MergePatchFileBuilder.Build(Identity(), Records(), Manifest());

		Assert.Equal(new[]
		{
			"Localization/English/zzzz_BG3MM_MergedPatch.loca.xml",
			$"Mods/{Folder}/BG3MM_MergePatch.json",
			$"Mods/{Folder}/meta.lsx",
			$"Public/{Folder}/ClassDescriptions/ClassDescriptions.lsx",
			$"Public/{Folder}/Lists/SpellLists.lsx",
			$"Public/{Folder}/Progressions/Progressions.lsx",
			$"Public/{Folder}/Stats/Generated/Data/BG3MM_Merged.txt",
			$"Public/{Folder}/Stats/Generated/Data/Passive.txt",
			$"Public/{Folder}/Stats/Generated/Data/Weapon.txt",
		}, files.Keys);
	}

	[Fact]
	public void Build_StatsAreSortedWithParentsFirst()
	{
		var files = MergePatchFileBuilder.Build(Identity(), Records(), Manifest());

		var passive = StatsTxtReader.Read(files[$"Public/{Folder}/Stats/Generated/Data/Passive.txt"], "x");
		Assert.Equal(new[] { "Parent", "Child", "Zed" }, passive.Select(x => x.Key));
		Assert.Equal("Parent", passive[1].Using);
	}

	[Fact]
	public void Build_FilesReadBackToTheSameRecords()
	{
		var records = Records();
		var files = MergePatchFileBuilder.Build(Identity(), records, Manifest());

		var progressions = LsxRecordReader.Read(files[$"Public/{Folder}/Progressions/Progressions.lsx"], "x");
		Assert.Equal(records.Where(x => x.Kind == MergeRecordKind.Progression).Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal), progressions.Select(x => x.Key));
		Assert.True(LayeredRecordStore.AreEquivalent(records.First(x => x.Kind == MergeRecordKind.Progression), progressions[0]));

		var loca = LocaRecordReader.Read(files[MergePatchFileBuilder.LocaPath], "x");
		Assert.Equal(3, loca.Count);
		Assert.Equal(records.First(x => x.Kind == MergeRecordKind.LocaHandle).GetValue("Text"), loca[0].GetValue("Text"));
	}

	[Fact]
	public void Build_IsDeterministic()
	{
		var records = Records();
		var first = MergePatchFileBuilder.Build(Identity(), records, Manifest());
		var reversed = Enumerable.Reverse(Records()).ToList();
		var second = MergePatchFileBuilder.Build(Identity(), reversed, Manifest());

		Assert.Equal(first.Keys, second.Keys);
		foreach (var kvp in first)
		{
			Assert.Equal(kvp.Value, second[kvp.Key]);
		}
	}

	[Fact]
	public void Build_DuplicateIdsKeepLast()
	{
		var first = Stat("Same", null, "Public/A/Stats/Generated/Data/Passive.txt");
		var last = Stat("Same", null, "Public/A/Stats/Generated/Data/Passive.txt");
		last.Fields[0].Value = "Last";

		var files = MergePatchFileBuilder.Build(Identity(), new[] { first, last }, Manifest());

		var record = Assert.Single(StatsTxtReader.Read(files[$"Public/{Folder}/Stats/Generated/Data/Passive.txt"], "x"));
		Assert.Equal("Last", record.GetValue("Boosts"));
	}

	[Fact]
	public void Meta_MatchesModFormat()
	{
		var meta = MergePatchFileBuilder.Build(Identity(), new MergeRecord[0], Manifest())[$"Mods/{Folder}/meta.lsx"];

		Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<save>\r\n    <version major=\"4\" minor=\"8\" revision=\"0\" build=\"200\"/>\r\n    <region id=\"Config\">\r\n", meta);
		Assert.Contains("                <node id=\"Conflicts\"/>\r\n", meta);

		var doc = XDocument.Parse(meta);
		var moduleInfo = doc.Descendants("node").Single(x => (string)x.Attribute("id") == "ModuleInfo");
		string Value(XElement node, string id) => (string)node.Elements("attribute").Single(x => (string)x.Attribute("id") == id).Attribute("value");
		Assert.Equal(Folder, Value(moduleInfo, "Folder"));
		Assert.Equal("BG3MM Merged Patch", Value(moduleInfo, "Name"));
		Assert.Equal("0123abcd-0000-0000-0000-000000000000", Value(moduleInfo, "UUID"));
		Assert.Equal("36028797018963969", Value(moduleInfo, "Version64"));
		Assert.Equal("BG3ModManager (generated)", Value(moduleInfo, "Author"));

		var dependencies = doc.Descendants("node").Where(x => (string)x.Attribute("id") == "ModuleShortDesc").ToList();
		Assert.Equal(new[] { MergePatchIdentity.GustavXUUID, "a-uuid", "b-uuid" }, dependencies.Select(x => Value(x, "UUID")));
		Assert.Equal("GustavX", Value(dependencies[0], "Folder"));
		Assert.Equal("Mod A & Co", Value(dependencies[1], "Name"));
		Assert.Equal("2", Value(dependencies[2], "Version64"));
	}

	[Fact]
	public void Meta_BaseDependencyCanBeLeftOut()
	{
		var identity = Identity();
		identity.BaseDependency = null;

		var meta = MergePatchFileBuilder.BuildMeta(identity);

		Assert.DoesNotContain(MergePatchIdentity.GustavXUUID, meta);
	}

	[Fact]
	public void Manifest_HasInputsAndOrderHash()
	{
		var files = MergePatchFileBuilder.Build(Identity(), Records(), Manifest());
		var json = files[$"Mods/{Folder}/BG3MM_MergePatch.json"];

		Assert.DoesNotContain("\r", json);
		using var doc = JsonDocument.Parse(json);
		var root = doc.RootElement;
		Assert.Equal("1.0.0", root.GetProperty("GeneratorVersion").GetString());
		Assert.Equal("0123abcd-0000-0000-0000-000000000000", root.GetProperty("PatchUUID").GetString());
		Assert.Equal(36028797018963969, root.GetProperty("Version64").GetInt64());
		Assert.Equal(64, root.GetProperty("OrderHash").GetString().Length);
		var inputs = root.GetProperty("Inputs").EnumerateArray().ToList();
		Assert.Equal(new[] { MergeRecordLayer.BaseGameUUID, "a-uuid" }, inputs.Select(x => x.GetProperty("ModUUID").GetString()));
		Assert.Equal("fa", inputs[1].GetProperty("Fingerprint").GetString());
		Assert.Contains($"Mods/{Folder}/meta.lsx", root.GetProperty("Files").EnumerateArray().Select(x => x.GetString()));
	}

	[Fact]
	public void ComputeOrderHash_DependsOnOrder()
	{
		var ab = MergePatchFileBuilder.ComputeOrderHash(new[] { "a", "b" });

		Assert.Equal(ab, MergePatchFileBuilder.ComputeOrderHash(new[] { "a", "b" }));
		Assert.NotEqual(ab, MergePatchFileBuilder.ComputeOrderHash(new[] { "b", "a" }));
	}

	[Theory]
	[InlineData("GustavX")]
	[InlineData("gustavdev")]
	[InlineData("Shared")]
	[InlineData("SharedDev")]
	[InlineData("Honour")]
	[InlineData("HonourX")]
	[InlineData("")]
	[InlineData("a/b")]
	[InlineData("..")]
	public void Build_RejectsBaseGameAndInvalidFolders(string folder)
	{
		var identity = Identity();
		identity.Folder = folder;

		Assert.Throws<ArgumentException>(() => MergePatchFileBuilder.Build(identity, Records(), Manifest()));
	}

	[Fact]
	public void Build_RejectsMissingUuid()
	{
		var identity = Identity();
		identity.UUID = "";

		Assert.Throws<ArgumentException>(() => MergePatchFileBuilder.Build(identity, Records(), Manifest()));
	}

	[Fact]
	public void Build_NeverWritesUnderBaseGameFolders()
	{
		// Records from base game paths still go to the patch's own folder.
		var record = Stat("Rage", null, "Public/GustavX/Stats/Generated/Data/Passive.txt");
		var list = LsxRecordReader.Read(MergeRecordExtractorTests.SpellListsWithMergedInto, "Public/Shared/Lists/SpellLists.lsx")[0];

		var files = MergePatchFileBuilder.Build(Identity(), new[] { record, list }, Manifest());

		foreach (var path in files.Keys)
		{
			var parts = path.Split('/');
			Assert.False(MergePatchFileBuilder.IsBaseGameFolder(parts[1]), path);
		}
	}

	[Fact]
	public void Build_WritesAllOtherKinds()
	{
		var records = new List<MergeRecord>();
		records.AddRange(TreasureTableReader.Read(TreasureTableTests.Larian, "Public/A/Stats/Generated/TreasureTable.txt"));
		records.AddRange(EquipmentTxtReader.Read(EquipmentTxtTests.Larian, "Public/A/Stats/Generated/Equipment.txt"));
		records.AddRange(ItemCombosTxtReader.Read(ItemCombosTxtTests.Larian, "Public/A/Stats/Generated/ItemCombos.txt"));
		records.AddRange(LsxRecordReader.Read(RootTemplateTests.LsLibStyle, "Public/A/RootTemplates/_merged.lsf"));
		records.Add(new MergeRecord
		{
			Kind = MergeRecordKind.Race, Key = "r1", Type = "Race", Region = "Races",
			Fields = new List<MergeField> { new MergeField { Name = "UUID", ValueType = "guid", Value = "r1" } }
		});

		var files = MergePatchFileBuilder.Build(Identity(), records, Manifest());

		Assert.Equal(new[]
		{
			$"Mods/{Folder}/BG3MM_MergePatch.json",
			$"Mods/{Folder}/meta.lsx",
			$"Public/{Folder}/Races/Races.lsx",
			$"Public/{Folder}/RootTemplates/_merged.lsf.lsx",
			$"Public/{Folder}/Stats/Generated/Equipment.txt",
			$"Public/{Folder}/Stats/Generated/ItemCombos.txt",
			$"Public/{Folder}/Stats/Generated/TreasureTable.txt",
		}, files.Keys);

		var tables = TreasureTableReader.Read(files[$"Public/{Folder}/Stats/Generated/TreasureTable.txt"], "x");
		Assert.Equal(new[] { "TEST_Gold", "TEST_Supplies", "TEST_Trader" }, tables.Select(x => x.Key));
		// The patch's tables are complete, so they replace rather than append.
		Assert.DoesNotContain("CanMerge", files[$"Public/{Folder}/Stats/Generated/TreasureTable.txt"]);
		Assert.StartsWith(TreasureTableWriter.Header, files[$"Public/{Folder}/Stats/Generated/TreasureTable.txt"]);

		Assert.Equal(3, EquipmentTxtReader.Read(files[$"Public/{Folder}/Stats/Generated/Equipment.txt"], "x").Count);
		Assert.Equal(new[] { "TEST_Combo", "TEST_Combo_1" }, ItemCombosTxtReader.Read(files[$"Public/{Folder}/Stats/Generated/ItemCombos.txt"], "x").Select(x => x.Key));

		var templates = files[$"Public/{Folder}/RootTemplates/_merged.lsf.lsx"];
		Assert.Contains("<region id=\"Templates\">", templates);
		Assert.Equal(2, LsxRecordReader.Read(templates, "x").Count);
		Assert.Equal("r1", Assert.Single(LsxRecordReader.Read(files[$"Public/{Folder}/Races/Races.lsx"], "x")).Key);
	}
}
