using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

/// <summary>
/// End to end: in-memory mod files -> FindConflicts -> Merge -> BuildFiles -> the output read back with the readers.
/// All fixtures are hand-written in the game's formats.
/// </summary>
public class MergePatchPipelineTests
{
	private const string PatchFolder = "BG3MM_MergedPatch_test";

	private static MergePatchIdentity Identity() => new MergePatchIdentity
	{
		UUID = "0123abcd-0000-0000-0000-000000000000",
		Folder = PatchFolder,
		Name = "BG3MM Merged Patch",
		Version64 = 36028797018963969
	};

	private static string Entry(string name, string type, string usingName, params string[] data)
	{
		var text = $"new entry \"{name}\"\ntype \"{type}\"\n";
		if (usingName != null)
		{
			text += $"using \"{usingName}\"\n";
		}
		for (var i = 0; i + 1 < data.Length; i += 2)
		{
			text += $"data \"{data[i]}\" \"{data[i + 1]}\"\n";
		}
		return text + "\n";
	}

	private static string Attribute(string id, string value, string type = "LSString") => $"<attribute id=\"{id}\" type=\"{type}\" value=\"{value}\"/>";

	private static string Node(string id, string attributes, string children = "")
	{
		var childXml = children != "" ? $"<children>{children}</children>" : "";
		return $"<node id=\"{id}\">{attributes}{childXml}</node>";
	}

	private static string Lsx(string region, params string[] nodes)
	{
		return $"<?xml version=\"1.0\" encoding=\"utf-8\"?><save><version major=\"4\" minor=\"0\" revision=\"9\" build=\"0\"/><region id=\"{region}\"><node id=\"root\"><children>{String.Concat(nodes)}</children></node></region></save>";
	}

	private static string Templates(params string[] nodes)
	{
		return $"<?xml version=\"1.0\" encoding=\"utf-8\"?><save><version major=\"4\" minor=\"0\" revision=\"9\" build=\"328\"/><region id=\"Templates\"><node id=\"Templates\"><children>{String.Concat(nodes)}</children></node></region></save>";
	}

	private static string Progression(params string[] subclasses)
	{
		var children = Node("SubClasses", "", String.Concat(subclasses.Select(x => Node("SubClass", Attribute("Object", x, "guid")))));
		var attributes = Attribute("Level", "3", "uint8") + Attribute("Name", "Barbarian") + Attribute("TableUUID", "table-1", "guid") + Attribute("UUID", "prog-barbarian-3", "guid");
		return Lsx("Progressions", Node("Progression", attributes, children));
	}

	private static string Template(string visual, params string[] inventory)
	{
		var attributes = Attribute("MapKey", "template-guard", "FixedString") + Attribute("Name", "Guard") + Attribute("Type", "character", "FixedString") + Attribute("VisualTemplate", visual, "FixedString");
		var children = inventory.Length > 0 ? Node("InventoryList", "", String.Concat(inventory.Select(x => Node("InventoryItem", Attribute("Object", x, "FixedString"))))) : "";
		return Templates(Node("GameObjects", attributes, children));
	}

	private static string Loca(string text, string version) =>
		$"<?xml version=\"1.0\" encoding=\"utf-8\"?><contentList><content contentuid=\"h0001\" version=\"{version}\">{text}</content></contentList>";

	private static string StatsPath(string folder, string file) => $"Public/{folder}/Stats/Generated/Data/{file}";

	private static MergeRecord ReadOne(Dictionary<string, string> files, string path, MergeRecordKind kind, string key)
	{
		Assert.True(files.ContainsKey(path), $"Missing {path}. Files: {String.Join(", ", files.Keys)}");
		var records = MergeRecordExtractor.ReadFile(path.Replace(".lsf.lsx", ".lsx"), files[path]);
		var record = records.SingleOrDefault(x => x.Kind == kind && x.Key == key);
		Assert.NotNull(record);
		return record;
	}

	private static Dictionary<string, string> Build(MergePatchPipeline pipeline, List<MergeRecordResult> results)
	{
		return pipeline.BuildFiles(results, Identity(), new MergePatchManifest());
	}

	[Fact]
	public void Stats_DisjointFieldChanges_BothWritten()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add(StatsPath("Shared", "Weapon.txt"), Entry("WPN_Test", "Weapon", "_BaseWeapon", "Damage", "1d6", "Weight", "1"));
		var a = TestFileSource.Mod("A").Add(StatsPath("A", "Weapon.txt"), Entry("WPN_Test", "Weapon", "WPN_Test", "Damage", "2d6"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B", "Weapon.txt"), Entry("WPN_Test", "Weapon", "_BaseWeapon", "Damage", "1d6", "Weight", "3"));
		var pipeline = new MergePatchPipeline();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, new MergeDecisionStore());
		var files = Build(pipeline, results);

		var record = ReadOne(files, $"Public/{PatchFolder}/Stats/Generated/Data/Weapon.txt", MergeRecordKind.StatsEntry, "WPN_Test");
		Assert.Equal("Weapon", record.Type);
		Assert.Equal("_BaseWeapon", record.Using);
		Assert.Equal("2d6", record.GetValue("Damage"));
		Assert.Equal("3", record.GetValue("Weight"));
		Assert.Null(record.GetField("type"));
		Assert.Null(record.GetField("using"));
		Assert.DoesNotContain("data \"type\"", files[$"Public/{PatchFolder}/Stats/Generated/Data/Weapon.txt"]);
	}

	[Fact]
	public void Progression_TwoSubclassMods_BothSubclassesWritten()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/Progressions/Progressions.lsx", Progression("sub-1", "sub-2"));
		var a = TestFileSource.Mod("A").Add("Public/A/Progressions/Progressions.lsx", Progression("sub-1", "sub-2", "sub-a"));
		var b = TestFileSource.Mod("B").Add("Public/B/Progressions/Progressions.lsx", Progression("sub-1", "sub-2", "sub-b"));
		var pipeline = new MergePatchPipeline();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, new MergeDecisionStore());
		var result = Assert.Single(results);
		Assert.Equal(MergeStatus.AutoMerged, result.Status);

		var files = Build(pipeline, results);
		var record = ReadOne(files, $"Public/{PatchFolder}/Progressions/Progressions.lsx", MergeRecordKind.Progression, "prog-barbarian-3");
		var subclasses = record.Children.Single(x => x.Id == "SubClasses").Children;
		Assert.Equal(new[] { "sub-1", "sub-2", "sub-a", "sub-b" }, subclasses.Select(x => x.Fields.Single().Value));
		Assert.Equal("uint8", record.GetField("Level").ValueType);
	}

	[Fact]
	public void SpellList_AndClassDescriptionAndRace_ChildrenUnioned()
	{
		string spells(string list) => Lsx("SpellLists", Node("SpellList", Attribute("Name", "Cantrips", "FixedString") + Attribute("Spells", list) + Attribute("UUID", "list-1", "guid")));
		string race(params string[] eyes) => Lsx("Races", Node("Race", Attribute("Name", "Elf", "FixedString") + Attribute("UUID", "race-1", "guid"),
			String.Concat(eyes.Select(x => Node("EyeColors", Attribute("Object", x, "guid"))))));

		var vanilla = TestFileSource.BaseGame("Shared")
			.Add("Public/Shared/Lists/SpellLists.lsx", spells("Target_A;Target_B"))
			.Add("Public/Shared/Races/Races.lsx", race("eye-1"));
		var a = TestFileSource.Mod("A")
			.Add("Public/A/Lists/SpellLists.lsx", spells("Target_A;Target_B;Target_ModA"))
			.Add("Public/A/Races/Races.lsx", race("eye-1", "eye-a"));
		var b = TestFileSource.Mod("B")
			.Add("Public/B/Lists/SpellLists.lsx", spells("Target_A;Target_ModB"))
			.Add("Public/B/Races/Races.lsx", race("eye-1", "eye-b"));
		var pipeline = new MergePatchPipeline();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, new MergeDecisionStore());
		Assert.Equal(2, results.Count);
		var files = Build(pipeline, results);

		var list = ReadOne(files, $"Public/{PatchFolder}/Lists/SpellLists.lsx", MergeRecordKind.List, "list-1");
		Assert.Equal("Target_A;Target_ModA;Target_ModB", list.GetValue("Spells"));
		var merged = ReadOne(files, $"Public/{PatchFolder}/Races/Races.lsx", MergeRecordKind.Race, "race-1");
		Assert.Equal(new[] { "eye-1", "eye-a", "eye-b" }, merged.Children.Select(x => x.Fields.Single().Value));
	}

	[Fact]
	public void RootTemplate_Clash_NeedsDecisionAndWritesTheLaterMod()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/RootTemplates/_merged.lsx", Template("visual-0", "item-1"));
		var a = TestFileSource.Mod("A").Add("Public/A/RootTemplates/_merged.lsx", Template("visual-a", "item-1", "item-a"));
		var b = TestFileSource.Mod("B").Add("Public/B/RootTemplates/_merged.lsx", Template("visual-b", "item-1"));
		var pipeline = new MergePatchPipeline();
		var decisions = new MergeDecisionStore();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, decisions);
		var result = Assert.Single(results);
		Assert.Equal(MergeStatus.NeedsDecision, result.GetField("VisualTemplate").Status);
		Assert.Single(MergeEngine.GetPendingDecisions(results));

		var files = Build(pipeline, results);
		var path = $"Public/{PatchFolder}/RootTemplates/_merged.lsf.lsx";
		var record = ReadOne(files, path, MergeRecordKind.RootTemplate, "template-guard");
		Assert.Equal("visual-b", record.GetValue("VisualTemplate"));
		Assert.Equal(new[] { "item-1", "item-a" }, record.Children.Single().Children.Select(x => x.Fields.Single().Value));

		// After the user picks Mod A, the rebuild writes Mod A's value.
		pipeline.Engine.Decide(result, "VisualTemplate", "A-uuid", null, decisions);
		files = Build(pipeline, results);
		Assert.Equal("visual-a", ReadOne(files, path, MergeRecordKind.RootTemplate, "template-guard").GetValue("VisualTemplate"));
		var again = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, decisions);
		Assert.Equal(MergeStatus.UserResolved, again.Single().Status);
	}

	[Fact]
	public void TreasureTable_Union_WrittenAsAFullTable()
	{
		const string path = "Stats/Generated/TreasureTable.txt";
		var vanilla = TestFileSource.BaseGame("Shared").Add($"Public/Shared/{path}",
			"new treasuretable \"TT_Guard\"\nnew subtable \"1,1\"\nobject category \"I_Gold\",1,0,0,0,0,0,0,0\n");
		var a = TestFileSource.Mod("A").Add($"Public/A/{path}",
			"new treasuretable \"TT_Guard\"\nnew subtable \"1,1\"\nobject category \"I_Gold\",1,0,0,0,0,0,0,0\nobject category \"I_Sword_A\",1,0,0,0,0,0,0,0\n");
		var b = TestFileSource.Mod("B").Add($"Public/B/{path}",
			"new treasuretable \"TT_Guard\"\nnew subtable \"1,1\"\nobject category \"I_Gold\",1,0,0,0,0,0,0,0\nnew subtable \"-1\"\nobject category \"I_Gem_B\",1,0,0,0,0,0,0,0\n");
		var c = TestFileSource.Mod("C").Add($"Public/C/{path}",
			"new treasuretable \"TT_Guard\"\nCanMerge 1\nnew subtable \"1,1\"\nobject category \"I_Potion_C\",1,0,0,0,0,0,0,0\n");
		var pipeline = new MergePatchPipeline();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b, c }, new MergeDecisionStore());
		var result = Assert.Single(results);
		Assert.Equal(MergeStatus.AutoMerged, result.Status);

		var files = Build(pipeline, results);
		var text = files[$"Public/{PatchFolder}/{path}"];
		Assert.DoesNotContain("CanMerge", text);
		var table = ReadOne(files, $"Public/{PatchFolder}/{path}", MergeRecordKind.TreasureTable, "TT_Guard");
		Assert.Equal(new[] { "1,1", "-1", "1,1" }, table.Children.Select(x => x.Fields[0].Value));
		Assert.Equal(new[] { "I_Gold", "I_Sword_A" }, table.Children[0].Children.Select(x => x.Key));
		Assert.Equal(new[] { "I_Gem_B" }, table.Children[1].Children.Select(x => x.Key));
		Assert.Equal(new[] { "I_Potion_C" }, table.Children[2].Children.Select(x => x.Key));
	}

	[Fact]
	public void Equipment_AndItemCombos_Merged()
	{
		const string equipmentPath = "Stats/Generated/Equipment.txt";
		const string combosPath = "Stats/Generated/ItemCombos.txt";
		string equipment(string weaponSet, params string[] entries) =>
			$"new equipment \"EQP_Guard\"\nadd initialweaponset \"{weaponSet}\"\nadd equipmentgroup\n" + String.Concat(entries.Select(x => $"add equipment entry \"{x}\"\n"));
		string combo(string obj, string transform) =>
			$"new ItemCombination \"Combo_Test\"\ndata \"Type 1\" \"Object\"\ndata \"Object 1\" \"{obj}\"\ndata \"Transform 1\" \"{transform}\"\n\n";

		var vanilla = TestFileSource.BaseGame("Shared")
			.Add($"Public/Shared/{equipmentPath}", equipment("Melee", "WPN_Mace"))
			.Add($"Public/Shared/{combosPath}", combo("OBJ_A", "None"));
		var a = TestFileSource.Mod("A")
			.Add($"Public/A/{equipmentPath}", equipment("Ranged", "WPN_Mace", "WPN_Dagger"))
			.Add($"Public/A/{combosPath}", combo("OBJ_B", "None"));
		var b = TestFileSource.Mod("B")
			.Add($"Public/B/{equipmentPath}", equipment("Melee", "WPN_Mace", "ARM_Shield"))
			.Add($"Public/B/{combosPath}", combo("OBJ_A", "Consume"));
		var pipeline = new MergePatchPipeline();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, new MergeDecisionStore());
		Assert.Equal(2, results.Count);
		var files = Build(pipeline, results);

		var set = ReadOne(files, $"Public/{PatchFolder}/{equipmentPath}", MergeRecordKind.Equipment, "EQP_Guard");
		Assert.Equal("Ranged", set.GetValue("InitialWeaponSet"));
		Assert.Equal(new[] { "WPN_Mace", "WPN_Dagger", "ARM_Shield" }, set.Children.Single().Children.Select(x => x.Key));

		var merged = ReadOne(files, $"Public/{PatchFolder}/{combosPath}", MergeRecordKind.ItemCombo, "Combo_Test");
		Assert.Equal("ItemCombination", merged.Type);
		Assert.Equal("OBJ_B", merged.GetValue("Object 1"));
		Assert.Equal("Consume", merged.GetValue("Transform 1"));
	}

	[Fact]
	public void Loca_TextFromTheChangingModWithVersionAboveAll()
	{
		var vanilla = TestFileSource.BaseGame("English").Add("Localization/English/english.xml", Loca("Fire Bolt", "1"));
		var a = TestFileSource.Mod("A").Add("Localization/English/a.xml", Loca("Firebolt", "2"));
		var b = TestFileSource.Mod("B").Add("Localization/English/b.xml", Loca("Fire Bolt", "4"));
		var pipeline = new MergePatchPipeline();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, new MergeDecisionStore());
		var files = Build(pipeline, results);

		var record = ReadOne(files, MergePatchFileBuilder.LocaPath, MergeRecordKind.LocaHandle, "h0001");
		Assert.Equal("Firebolt", record.GetValue("Text"));
		Assert.Equal("5", record.GetValue("Version"));
	}

	[Fact]
	public void LaterModForRemaining_ThenBuild_WritesFlaggedDefaults()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add(StatsPath("Shared", "Weapon.txt"), Entry("WPN_Test", "Weapon", null, "Damage", "1d6"));
		var a = TestFileSource.Mod("A").Add(StatsPath("A", "Weapon.txt"), Entry("WPN_Test", "Weapon", null, "Damage", "2d6"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B", "Weapon.txt"), Entry("WPN_Test", "Weapon", null, "Damage", "3d6"));
		var pipeline = new MergePatchPipeline();
		var decisions = new MergeDecisionStore();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, decisions);
		Assert.Equal(1, pipeline.Engine.UseLaterModForRemaining(results, decisions));
		Assert.Equal(MergeStatus.DefaultedToLaterMod, results.Single().Status);

		var files = Build(pipeline, results);
		Assert.Equal("3d6", ReadOne(files, $"Public/{PatchFolder}/Stats/Generated/Data/Weapon.txt", MergeRecordKind.StatsEntry, "WPN_Test").GetValue("Damage"));
	}

	[Fact]
	public void PickedWinnerRecords_AreLeftToLoadOrder()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add(StatsPath("Shared", "Weapon.txt"), Entry("WPN_Test", "Weapon", null, "Damage", "1d6"));
		var a = TestFileSource.Mod("A").Add(StatsPath("A", "Weapon.txt"), Entry("WPN_Test", "Weapon", null, "Damage", "2d6"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B", "Armor.txt"), Entry("WPN_Test", "Armor", null, "ArmorClass", "12"));
		var pipeline = new MergePatchPipeline();

		var results = pipeline.Analyze(new[] { vanilla }, new[] { a, b }, new MergeDecisionStore());
		Assert.Equal(MergeStatus.PickedWinner, results.Single().Status);

		var files = Build(pipeline, results);
		Assert.DoesNotContain(files.Keys, x => x.Contains("/Stats/"));
		Assert.Contains($"Mods/{PatchFolder}/meta.lsx", files.Keys);
	}

	[Fact]
	public void FindConflicts_NoConflicts_EmptyAndBuildStillWritesMeta()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A", "Weapon.txt"), Entry("WPN_A", "Weapon", null, "Damage", "2d6"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B", "Weapon.txt"), Entry("WPN_B", "Weapon", null, "Damage", "3d6"));
		var pipeline = new MergePatchPipeline();

		Assert.Empty(pipeline.FindConflicts(Array.Empty<IMergeFileSource>(), new[] { a, b }));
		var files = Build(pipeline, new List<MergeRecordResult>());
		Assert.Equal(2, files.Count);
	}

	[Fact]
	public void Analyze_SameInputGivesIdenticalFiles()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/Progressions/Progressions.lsx", Progression("sub-1"));
		var a = TestFileSource.Mod("A").Add("Public/A/Progressions/Progressions.lsx", Progression("sub-1", "sub-a"));
		var b = TestFileSource.Mod("B").Add("Public/B/Progressions/Progressions.lsx", Progression("sub-1", "sub-b"));
		var pipeline = new MergePatchPipeline();

		var first = Build(pipeline, pipeline.Analyze(new[] { vanilla }, new[] { a, b }, new MergeDecisionStore()));
		var second = Build(pipeline, pipeline.Analyze(new[] { vanilla }, new[] { a, b }, new MergeDecisionStore()));
		Assert.Equal(first, second);
	}
}
