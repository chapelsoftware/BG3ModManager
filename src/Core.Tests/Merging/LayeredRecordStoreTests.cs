using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class LayeredRecordStoreTests
{
	private static string StatsPath(string folder, string file = "Passive.txt") => $"Public/{folder}/Stats/Generated/Data/{file}";

	private static string Entry(string name, string type, string usingName, params string[] data)
	{
		var text = $"new entry \"{name}\"\r\ntype \"{type}\"\r\n";
		if (usingName != null)
		{
			text += $"using \"{usingName}\"\r\n";
		}
		for (var i = 0; i < data.Length; i += 2)
		{
			text += $"data \"{data[i]}\" \"{data[i + 1]}\"\r\n";
		}
		return text + "\r\n";
	}

	private static string SpellLists(params string[] uuidAndSpells)
	{
		var nodes = "";
		for (var i = 0; i < uuidAndSpells.Length; i += 2)
		{
			nodes += $"<node id=\"SpellList\"><attribute id=\"Spells\" type=\"LSString\" value=\"{uuidAndSpells[i + 1]}\"/><attribute id=\"UUID\" type=\"guid\" value=\"{uuidAndSpells[i]}\"/></node>";
		}
		return $"<save><region id=\"SpellLists\"><node id=\"root\"><children>{nodes}</children></node></region></save>";
	}

	private static string Progression(string uuid, params string[] subClasses)
	{
		var children = String.Concat(subClasses.Select(x => $"<node id=\"SubClass\"><attribute id=\"Object\" type=\"guid\" value=\"{x}\"/></node>"));
		return "<save><region id=\"Progressions\"><node id=\"root\"><children><node id=\"Progression\">" +
			$"<attribute id=\"Level\" type=\"uint8\" value=\"3\"/><attribute id=\"Name\" type=\"LSString\" value=\"Barbarian\"/><attribute id=\"UUID\" type=\"guid\" value=\"{uuid}\"/>" +
			$"<children><node id=\"SubClasses\"><children>{children}</children></node></children></node></children></node></region></save>";
	}

	private static TestFileSource Vanilla()
	{
		return TestFileSource.BaseGame("Shared")
			.Add(StatsPath("Shared"), Entry("Rage", "PassiveData", null, "DisplayName", "h1;1", "Boosts", "A", "Icon", "I"));
	}

	[Fact]
	public void TwoModsChangingVanillaEntry_Conflict()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", null, "DisplayName", "h1;1", "Boosts", "B", "Icon", "I"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", null, "DisplayName", "h1;1", "Boosts", "A", "Icon", "J"));
		var c = TestFileSource.Mod("C").Add(StatsPath("C"), Entry("Other", "PassiveData", null));

		var conflicts = new LayeredRecordStore(new[] { Vanilla() }, new[] { a, b, c }).FindConflicts();

		var conflict = Assert.Single(conflicts);
		Assert.Equal("StatsEntry:Rage", conflict.RecordId);
		Assert.Equal(MergeRecordKind.StatsEntry, conflict.Kind);
		Assert.Equal("A", conflict.Base.GetValue("Boosts"));
		Assert.Equal(StatsPath("Shared"), conflict.Base.SourcePath);
		Assert.Empty(conflict.BaseModUUIDs);
		Assert.Equal(new[] { "A-uuid", "B-uuid" }, conflict.Contenders.Select(x => x.ModUUID));
		Assert.Equal(new[] { "A", "B" }, conflict.Contenders.Select(x => x.ModName));
		Assert.Equal("B", conflict.Contenders[0].Record.GetValue("Boosts"));
		Assert.Equal("J", conflict.Contenders[1].Record.GetValue("Icon"));
		Assert.Equal(StatsPath("B"), conflict.Contenders[1].Record.SourcePath);

		var result = conflict.CreateResult();
		Assert.Equal(conflict.RecordId, result.Id);
		Assert.Same(conflict.Base, result.Base);
		Assert.Equal(2, result.Contenders.Count);
	}

	[Fact]
	public void OneMod_NoConflict()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", null, "Boosts", "B"));

		Assert.Empty(new LayeredRecordStore(new[] { Vanilla() }, new[] { a }).FindConflicts());
	}

	[Fact]
	public void NewEntryInTwoMods_BaseIsNull()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("New", "SpellData", null, "Level", "1"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("New", "SpellData", null, "Level", "2"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { Vanilla() }, new[] { a, b }).FindConflicts());

		Assert.Null(conflict.Base);
		Assert.Equal(2, conflict.Contenders.Count);
	}

	[Fact]
	public void BaseGameSelfUsingChain_TwoLinks_IsMaterialised()
	{
		var shared = Vanilla();
		var gustavX = TestFileSource.BaseGame("GustavX")
			.Add(StatsPath("GustavX"), Entry("Rage", "PassiveData", "Rage", "Boosts", "A2", "Extra", "E"));
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", "Rage", "Icon", "MyIcon"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { shared, gustavX }, new[] { a, b }).FindConflicts());

		Assert.Equal("", conflict.Base.Using);
		Assert.Equal(new[] { "DisplayName", "Boosts", "Icon", "Extra" }, conflict.Base.Fields.Select(x => x.Name));
		Assert.Equal("A2", conflict.Base.GetValue("Boosts"));
		Assert.Equal("E", conflict.Base.GetValue("Extra"));

		// Each contender is its delta applied on Base, flat: no self-using left.
		var recordA = conflict.Contenders[0].Record;
		Assert.Equal("", recordA.Using);
		Assert.Equal("MyIcon", recordA.GetValue("Icon"));
		Assert.Equal("A2", recordA.GetValue("Boosts"));
		Assert.Equal(StatsPath("A"), recordA.SourcePath);
		var recordB = conflict.Contenders[1].Record;
		Assert.Equal("B", recordB.GetValue("Boosts"));
		Assert.Equal("I", recordB.GetValue("Icon"));
		Assert.Equal(4, recordB.Fields.Count);
	}

	[Fact]
	public void SelfUsingChain_ThreeLinks_KeepsParentUsing()
	{
		var shared = TestFileSource.BaseGame("Shared")
			.Add(StatsPath("Shared", "Weapon.txt"), Entry("WPN_Sword", "Weapon", "_BaseWeapon", "Damage", "1d6", "Weight", "3"));
		var gustav = TestFileSource.BaseGame("Gustav")
			.Add(StatsPath("GustavDev", "Weapon.txt"), Entry("WPN_Sword", "Weapon", "WPN_Sword", "Damage", "1d8"));
		var gustavX = TestFileSource.BaseGame("GustavX")
			.Add(StatsPath("GustavX", "Weapon.txt"), Entry("WPN_Sword", "Weapon", "WPN_Sword", "Weight", "2", "Rarity", "Rare"));
		// Mod A: its own two-step chain inside one mod.
		var a = TestFileSource.Mod("A")
			.Add(StatsPath("A", "Weapon.txt"), Entry("WPN_Sword", "Weapon", "WPN_Sword", "Damage", "2d6") + Entry("WPN_Sword", "Weapon", "WPN_Sword", "Rarity", "Legendary"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B", "Weapon.txt"), Entry("WPN_Sword", "Weapon", "WPN_Sword", "Weight", "1"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { shared, gustav, gustavX }, new[] { a, b }).FindConflicts());

		Assert.Equal("_BaseWeapon", conflict.Base.Using);
		Assert.Equal("1d8", conflict.Base.GetValue("Damage"));
		Assert.Equal("2", conflict.Base.GetValue("Weight"));
		Assert.Equal("Rare", conflict.Base.GetValue("Rarity"));

		var recordA = conflict.Contenders[0].Record;
		Assert.Equal("_BaseWeapon", recordA.Using);
		Assert.Equal("2d6", recordA.GetValue("Damage"));
		Assert.Equal("Legendary", recordA.GetValue("Rarity"));
		Assert.Equal("2", recordA.GetValue("Weight"));

		var recordB = conflict.Contenders[1].Record;
		Assert.Equal("1d8", recordB.GetValue("Damage"));
		Assert.Equal("1", recordB.GetValue("Weight"));
	}

	[Fact]
	public void FullRedefinitionReplacesWholeEntry()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", null, "Boosts", "B"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", "Rage", "Boosts", "C"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { Vanilla() }, new[] { a, b }).FindConflicts());

		// A drops DisplayName and Icon, as the game would.
		Assert.Equal(new[] { "Boosts" }, conflict.Contenders[0].Record.Fields.Select(x => x.Name));
		Assert.Equal(3, conflict.Contenders[1].Record.Fields.Count);
	}

	[Fact]
	public void EarlierModThatDoesNotChangeTheRecord_IsFoldedIntoBase()
	{
		// E ships an exact copy of the vanilla entry (common with whole-file copies); D's self-using delta changes nothing.
		var e = TestFileSource.Mod("E").Add(StatsPath("E"), Entry("Rage", "PassiveData", null, "DisplayName", "h1;1", "Boosts", "A", "Icon", "I"));
		var d = TestFileSource.Mod("D").Add(StatsPath("D"), Entry("Rage", "PassiveData", "Rage", "Boosts", "A"));
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", "Rage", "Icon", "J"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { Vanilla() }, new[] { e, d, a, b }).FindConflicts());

		Assert.Equal(new[] { "E-uuid", "D-uuid" }, conflict.BaseModUUIDs);
		Assert.Equal(new[] { "A-uuid", "B-uuid" }, conflict.Contenders.Select(x => x.ModUUID));
		Assert.Equal("A", conflict.Base.GetValue("Boosts"));
	}

	[Fact]
	public void NoBaseRecord_FirstDefinerAlwaysCompetes()
	{
		// The base game has no entry. E defines it first, then F repeats E exactly.
		var e = TestFileSource.Mod("E").Add(StatsPath("E"), Entry("Shared_New", "SpellData", null, "Level", "1"));
		var f = TestFileSource.Mod("F").Add(StatsPath("F"), Entry("Shared_New", "SpellData", null, "Level", "1"));
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Shared_New", "SpellData", "Shared_New", "Level", "2"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Shared_New", "SpellData", "Shared_New", "Cost", "X"));

		var conflict = Assert.Single(new LayeredRecordStore(new TestFileSource[0], new[] { e, f, a, b }).FindConflicts());

		// E introduces the record, so it's a contender. F matches E but comes after it, so it's one too (in game it wins over E).
		Assert.Null(conflict.Base);
		Assert.Equal(new[] { "E-uuid", "F-uuid", "A-uuid", "B-uuid" }, conflict.Contenders.Select(x => x.ModUUID));
		Assert.Equal("", conflict.Contenders[2].Record.Using);
	}

	[Fact]
	public void IdenticalCopyBeforeSingleChange_NoConflict()
	{
		var e = TestFileSource.Mod("E").Add(StatsPath("E"), Entry("Rage", "PassiveData", null, "DisplayName", "h1;1", "Boosts", "A", "Icon", "I"));
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));

		Assert.Empty(new LayeredRecordStore(new[] { Vanilla() }, new[] { e, a }).FindConflicts());
	}

	[Fact]
	public void LaterIdenticalCopyAfterAChange_StillCompetes()
	{
		// In game, the later copy would undo A's change, so it has to be part of the merge.
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));
		var e = TestFileSource.Mod("E").Add(StatsPath("E"), Entry("Rage", "PassiveData", null, "DisplayName", "h1;1", "Boosts", "A", "Icon", "I"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { Vanilla() }, new[] { a, e }).FindConflicts());

		Assert.Equal(new[] { "A-uuid", "E-uuid" }, conflict.Contenders.Select(x => x.ModUUID));
	}

	[Fact]
	public void IdenticalOverrides_NoConflict()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", null, "DisplayName", "h1;1", "Boosts", "B", "Icon", "I"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));

		Assert.Empty(new LayeredRecordStore(new[] { Vanilla() }, new[] { a, b }).FindConflicts());
	}

	[Fact]
	public void IdenticalOverridesAndADifferentOne_Conflict()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));
		var c = TestFileSource.Mod("C").Add(StatsPath("C"), Entry("Rage", "PassiveData", "Rage", "Icon", "J"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { Vanilla() }, new[] { a, b, c }).FindConflicts());

		Assert.Equal(new[] { "A-uuid", "B-uuid", "C-uuid" }, conflict.Contenders.Select(x => x.ModUUID));
	}

	[Fact]
	public void IdenticalOverridesThenAVanillaCopy_StillConflict()
	{
		// The vanilla copy loaded last would undo A's and B's change, so the set isn't all the same version.
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", "Rage", "Boosts", "B"));
		var e = TestFileSource.Mod("E").Add(StatsPath("E"), Entry("Rage", "PassiveData", null, "DisplayName", "h1;1", "Boosts", "A", "Icon", "I"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { Vanilla() }, new[] { a, b, e }).FindConflicts());

		Assert.Equal(new[] { "A-uuid", "B-uuid", "E-uuid" }, conflict.Contenders.Select(x => x.ModUUID));
	}

	[Fact]
	public void MergedIntoRows_AreIgnored()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/Lists/SpellLists.lsx", SpellLists("11111111-0000-0000-0000-000000000001", "Base"));
		var addRow = "<save><region id=\"SpellLists\"><node id=\"root\"><children><node id=\"SpellList\">" +
			"<attribute id=\"MergedInto\" type=\"guid\" value=\"11111111-0000-0000-0000-000000000001\"/><attribute id=\"Spells\" type=\"LSString\" value=\"{0}\"/>" +
			"<attribute id=\"UUID\" type=\"guid\" value=\"22222222-0000-0000-0000-000000000001\"/></node></children></node></region></save>";
		var a = TestFileSource.Mod("A").Add("Public/A/Lists/SpellLists.lsx", String.Format(addRow, "X"));
		var b = TestFileSource.Mod("B").Add("Public/B/Lists/SpellLists.lsx", String.Format(addRow, "Y"));

		Assert.Empty(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());
	}

	[Fact]
	public void TwoSubclassModsOnSameProgression_Conflict()
	{
		const string uuid = "aaaaaaaa-0000-0000-0000-000000000003";
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/Progressions/Progressions.lsx", Progression(uuid, "b1", "b2"));
		var a = TestFileSource.Mod("A").Add("Public/A/Progressions/Progressions.lsx", Progression(uuid, "b1", "b2", "a1"));
		var b = TestFileSource.Mod("B").Add("Public/B/Progressions/Progressions.lsx", Progression(uuid.ToUpperInvariant(), "b1", "b2", "c1"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());

		Assert.Equal(MergeRecordKind.Progression, conflict.Kind);
		Assert.Equal(uuid, conflict.Key);
		Assert.Equal(new[] { "b1", "b2" }, conflict.Base.Children[0].Children.Select(x => x.Key));
		Assert.Equal(new[] { "b1", "b2", "a1" }, conflict.Contenders[0].Record.Children[0].Children.Select(x => x.Key));
		Assert.Equal(new[] { "b1", "b2", "c1" }, conflict.Contenders[1].Record.Children[0].Children.Select(x => x.Key));
	}

	[Fact]
	public void BaseGameFilesOfUncontestedKindsAreNotRead()
	{
		var vanilla = Vanilla()
			.Add("Localization/English/english.loca", LocaRecordTests.Loca)
			.Add("Public/Shared/Lists/SpellLists.lsx", SpellLists("11111111-0000-0000-0000-000000000001", "Base"));
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", null, "Boosts", "B"))
			.Add("Public/A/Lists/SpellLists.lsx", SpellLists("11111111-0000-0000-0000-000000000001", "Base;X"));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", null, "Boosts", "C"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());

		Assert.Equal("StatsEntry:Rage", conflict.RecordId);
		Assert.False(vanilla.ReadCounts.ContainsKey("Localization/English/english.loca"));
		Assert.False(vanilla.ReadCounts.ContainsKey("Public/Shared/Lists/SpellLists.lsx"));
	}

	[Fact]
	public void ModFilesWithoutContestedRecordsAreReadOnce()
	{
		var a = TestFileSource.Mod("A")
			.Add(StatsPath("A"), Entry("Rage", "PassiveData", null, "Boosts", "B"))
			.Add(StatsPath("A", "Spell_Target.txt"), Entry("OnlyA", "SpellData", null));
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("Rage", "PassiveData", null, "Boosts", "C"));

		new LayeredRecordStore(new[] { Vanilla() }, new[] { a, b }).FindConflicts();

		Assert.Equal(1, a.ReadCounts[StatsPath("A", "Spell_Target.txt")]);
		Assert.Equal(2, a.ReadCounts[StatsPath("A")]);
	}

	[Fact]
	public void LocaConflict()
	{
		var vanilla = TestFileSource.BaseGame("English").Add("Localization/English/english.loca", "<contentList><content contentuid=\"h1\" version=\"1\">Base</content></contentList>");
		var a = TestFileSource.Mod("A").Add("Localization/English/a.loca", "<contentList><content contentuid=\"h1\" version=\"2\">A text</content></contentList>");
		var b = TestFileSource.Mod("B").Add("Localization/English/b.xml", "<contentList><content contentuid=\"h1\" version=\"3\">B text</content></contentList>");

		var conflict = Assert.Single(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());

		Assert.Equal("LocaHandle:h1", conflict.RecordId);
		Assert.Equal("Base", conflict.Base.GetValue("Text"));
		Assert.Equal("B text", conflict.Contenders[1].Record.GetValue("Text"));
	}

	[Fact]
	public void ResultsAreSortedAndRepeatable()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Z", "PassiveData", null) + Entry("M", "PassiveData", null))
			.Add("Localization/English/a.loca", "<contentList><content contentuid=\"h1\">A</content></contentList>");
		var b = TestFileSource.Mod("B").Add(StatsPath("B"), Entry("M", "PassiveData", null, "X", "1") + Entry("Z", "PassiveData", null, "X", "1"))
			.Add("Localization/English/b.loca", "<contentList><content contentuid=\"h1\">B</content></contentList>");

		var first = new LayeredRecordStore(null, new[] { a, b }).FindConflicts();
		var second = new LayeredRecordStore(null, new[] { a, b }).FindConflicts();

		Assert.Equal(new[] { "StatsEntry:M", "StatsEntry:Z", "LocaHandle:h1" }, first.Select(x => x.RecordId));
		Assert.Equal(first.Select(x => x.RecordId), second.Select(x => x.RecordId));
	}

	[Fact]
	public void Cancellation_Throws()
	{
		var a = TestFileSource.Mod("A").Add(StatsPath("A"), Entry("Rage", "PassiveData", null));
		using var cts = new CancellationTokenSource();
		cts.Cancel();

		Assert.Throws<OperationCanceledException>(() => new LayeredRecordStore(null, new[] { a }).FindConflicts(cts.Token));
	}

	[Fact]
	public void Apply_DoesNotChangeInputs()
	{
		var previous = StatsTxtReader.Read(Entry("X", "Armor", null, "A", "1"), "p").Single();
		var delta = StatsTxtReader.Read(Entry("X", "Armor", "X", "A", "2"), "d").Single();

		var result = LayeredRecordStore.Apply(previous, delta);

		Assert.Equal("1", previous.GetValue("A"));
		Assert.Equal("2", result.GetValue("A"));
		Assert.Equal("d", result.SourcePath);
		Assert.True(LayeredRecordStore.IsSelfUsing(delta));
		Assert.False(LayeredRecordStore.IsSelfUsing(previous));
	}

	private const string TreasurePath = "Public/{0}/Stats/Generated/TreasureTable.txt";

	private static string Table(string name, bool canMerge, params string[] items)
	{
		var text = $"new treasuretable \"{name}\"\r\n";
		if (canMerge)
		{
			text += "CanMerge 1\r\n";
		}
		text += "new subtable \"1,1\"\r\n";
		foreach (var item in items)
		{
			text += $"object category \"{item}\",1,0,0,0,0,0,0,0\r\n";
		}
		return text;
	}

	private static TestFileSource TreasureMod(string name, string text) => TestFileSource.Mod(name).Add(String.Format(TreasurePath, name), text);

	[Fact]
	public void TreasureTable_OnlyCanMergeMods_NoConflict()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add(String.Format(TreasurePath, "Shared"), Table("TT_Trader", false, "Base"));
		var a = TreasureMod("A", Table("TT_Trader", true, "X"));
		var b = TreasureMod("B", Table("TT_Trader", true, "Y"));

		Assert.Empty(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());
	}

	[Fact]
	public void TreasureTable_ReplacerAndAppender_ConflictWithAppendMaterialised()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add(String.Format(TreasurePath, "Shared"), Table("TT_Trader", false, "Base"));
		var a = TreasureMod("A", Table("TT_Trader", false, "Replaced"));
		var b = TreasureMod("B", Table("TT_Trader", true, "Added"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());

		Assert.Equal(MergeRecordKind.TreasureTable, conflict.Kind);
		Assert.Equal(new[] { "Base" }, conflict.Base.Children.SelectMany(x => x.Children).Select(x => x.Key));
		Assert.Equal(new[] { "Replaced" }, conflict.Contenders[0].Record.Children.SelectMany(x => x.Children).Select(x => x.Key));
		// B appends to the base table: its version is the base table plus its subtable.
		Assert.Equal(new[] { "Base", "Added" }, conflict.Contenders[1].Record.Children.SelectMany(x => x.Children).Select(x => x.Key));
		Assert.Null(conflict.Contenders[1].Record.GetValue("CanMerge"));
	}

	[Fact]
	public void RootTemplate_TwoModsOverridingBaseTemplate_Conflict()
	{
		string Template(string name) => "<save><region id=\"Templates\"><node id=\"Templates\"><children><node id=\"GameObjects\">" +
			$"<attribute id=\"MapKey\" type=\"FixedString\" value=\"c56bbf29-0000-0000-0000-000000000001\"/><attribute id=\"Name\" type=\"LSString\" value=\"{name}\"/>" +
			"</node></children></node></region></save>";
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/RootTemplates/_merged.lsf", Template("Base"));
		var a = TestFileSource.Mod("A").Add("Public/A/RootTemplates/_merged.lsf", Template("A"));
		var b = TestFileSource.Mod("B").Add("Public/B/RootTemplates/c56bbf29.lsf", Template("B"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());

		Assert.Equal("RootTemplate:c56bbf29-0000-0000-0000-000000000001", conflict.RecordId);
		Assert.Equal("Base", conflict.Base.GetValue("Name"));
		Assert.Equal(new[] { "A", "B" }, conflict.Contenders.Select(x => x.Record.GetValue("Name")));
	}

	private const string BaseFileVersion = "145100352641827016";
	private const string NewerFileVersion = "144115207403209034";

	private static string SavedTemplate(string fileVersion, string visual = "visual-base", string icon = "icon-base")
	{
		return "<save><region id=\"Templates\"><node id=\"Templates\"><children><node id=\"GameObjects\">" +
			"<attribute id=\"MapKey\" type=\"FixedString\" value=\"c56bbf29-0000-0000-0000-000000000001\"/><attribute id=\"Name\" type=\"LSString\" value=\"Githyanki_Female_Player\"/>" +
			$"<attribute id=\"VisualTemplate\" type=\"FixedString\" value=\"{visual}\"/><attribute id=\"Icon\" type=\"FixedString\" value=\"{icon}\"/>" +
			$"<attribute id=\"_OriginalFileVersion_\" type=\"int64\" value=\"{fileVersion}\"/>" +
			"</node></children></node></region></save>";
	}

	private static TestFileSource TemplateMod(string name, string text) => TestFileSource.Mod(name).Add($"Public/{name}/RootTemplates/_merged.lsf", text);

	private static TestFileSource VanillaTemplate() => TestFileSource.BaseGame("Shared").Add("Public/Shared/RootTemplates/_merged.lsf", SavedTemplate(BaseFileVersion));

	[Fact]
	public void AreEquivalent_IgnoredFields_AreLeftOut()
	{
		var a = MergeTestRecords.Node(MergeRecordKind.RootTemplate, "t", "GameObjects", new[] { "Name", "X", "_OriginalFileVersion_", BaseFileVersion });
		var b = MergeTestRecords.Node(MergeRecordKind.RootTemplate, "t", "GameObjects", new[] { "_OriginalFileVersion_", NewerFileVersion, "Name", "X" });
		var noVersion = MergeTestRecords.Node(MergeRecordKind.RootTemplate, "t", "GameObjects", new[] { "Name", "X" });
		var renamed = MergeTestRecords.Node(MergeRecordKind.RootTemplate, "t", "GameObjects", new[] { "Name", "Y", "_OriginalFileVersion_", BaseFileVersion });
		var ignored = new[] { "_OriginalFileVersion_" };

		Assert.False(LayeredRecordStore.AreEquivalent(a, b));
		Assert.True(LayeredRecordStore.AreEquivalent(a, b, ignored));
		Assert.True(LayeredRecordStore.AreEquivalent(a, noVersion, ignored));
		Assert.False(LayeredRecordStore.AreEquivalent(a, renamed, ignored));
	}

	[Fact]
	public void RootTemplate_ModsOnlyResavingBaseTemplate_DontConflict()
	{
		var a = TemplateMod("A", SavedTemplate(NewerFileVersion));
		var b = TemplateMod("B", SavedTemplate("144115207403209035"));
		var c = TemplateMod("C", SavedTemplate(NewerFileVersion));

		Assert.Empty(new LayeredRecordStore(new[] { VanillaTemplate() }, new[] { a, b, c }).FindConflicts());
	}

	[Fact]
	public void RootTemplate_ResavingModFoldsIntoBase_RealChangesConflict()
	{
		var a = TemplateMod("A", SavedTemplate(NewerFileVersion));
		var b = TemplateMod("B", SavedTemplate(NewerFileVersion, "visual-b"));
		var c = TemplateMod("C", SavedTemplate(BaseFileVersion, "visual-c", "icon-c"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { VanillaTemplate() }, new[] { a, b, c }).FindConflicts());

		Assert.Equal(new[] { "A-uuid" }, conflict.BaseModUUIDs);
		Assert.Equal(new[] { "B", "C" }, conflict.Contenders.Select(x => x.ModName));
	}

	[Fact]
	public void RootTemplate_RulesWithoutMetadataFields_CompareEveryField()
	{
		var rules = MergeRulesLoader.CreateDefault();
		rules.GetKindRules(MergeRecordKind.RootTemplate).MetadataFields.Clear();
		var a = TemplateMod("A", SavedTemplate(NewerFileVersion));
		var b = TemplateMod("B", SavedTemplate("144115207403209035"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { VanillaTemplate() }, new[] { a, b }, rules).FindConflicts());

		Assert.Equal(2, conflict.Contenders.Count);
	}

	private static string OrderedTemplate(string fileVersion, string stats, bool reordered)
	{
		var tags = reordered
			? "<node id=\"Tag\"><attribute id=\"Object\" type=\"guid\" value=\"t2\"/></node><node id=\"Tag\"><attribute id=\"Object\" type=\"guid\" value=\"t1\"/></node>"
			: "<node id=\"Tag\"><attribute id=\"Object\" type=\"guid\" value=\"t1\"/></node><node id=\"Tag\"><attribute id=\"Object\" type=\"guid\" value=\"t2\"/></node>";
		var tagsNode = $"<node id=\"Tags\"><children>{tags}</children></node>";
		var bounds = "<node id=\"Bounds\"><attribute id=\"Height\" type=\"float\" value=\"2\"/></node>";
		var children = reordered ? tagsNode + bounds : bounds + tagsNode;
		return "<save><region id=\"Templates\"><node id=\"Templates\"><children><node id=\"GameObjects\">" +
			"<attribute id=\"MapKey\" type=\"FixedString\" value=\"c56bbf29-0000-0000-0000-000000000001\"/><attribute id=\"Name\" type=\"LSString\" value=\"Axe\"/>" +
			$"<attribute id=\"Stats\" type=\"FixedString\" value=\"{stats}\"/><attribute id=\"_OriginalFileVersion_\" type=\"int64\" value=\"{fileVersion}\"/>" +
			$"<children>{children}</children></node></children></node></region></save>";
	}

	[Fact]
	public void RootTemplate_ModOnlyReorderingChildren_FoldsIntoBase()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/RootTemplates/_merged.lsf", OrderedTemplate(BaseFileVersion, "Axe_Stats", false));
		// A lists the children (and the keyed tags) in another order and re-saves; only B really changes the template.
		var a = TemplateMod("A", OrderedTemplate(NewerFileVersion, "Axe_Stats", true));
		var b = TemplateMod("B", OrderedTemplate(BaseFileVersion, "Axe_Stats_Hard", false));

		Assert.Empty(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());
	}

	[Fact]
	public void AreEquivalent_KindRules_KeyedChildrenAsSetsUnlessOrdered()
	{
		var rules = MergeRulesLoader.CreateDefault();
		MergeRecord Template(params MergeChildNode[] children) => MergeTestRecords.Node(MergeRecordKind.RootTemplate, "t", "GameObjects", new[] { "Name", "X" }, children);
		MergeChildNode Tags(params string[] tags) => MergeTestRecords.Child("Tags", Array.Empty<string>(), tags.Select(x => MergeTestRecords.Child("Tag", new[] { "Object", x })).ToArray());
		MergeChildNode Skills(params string[] spells) => MergeTestRecords.Child("SkillList", Array.Empty<string>(), spells.Select(x => MergeTestRecords.Child("Skill", new[] { "Spell", x })).ToArray());
		MergeChildNode Indices(params string[] indices) => MergeTestRecords.Child("Indices", Array.Empty<string>(), indices.Select(x => MergeTestRecords.Child("Index", new[] { "Object", x })).ToArray());
		var kindRules = rules.GetKindRules(MergeRecordKind.RootTemplate);

		Assert.True(LayeredRecordStore.AreEquivalent(Template(Tags("t1", "t2"), Skills("s1")), Template(Skills("s1"), Tags("t2", "t1")), kindRules));
		Assert.False(LayeredRecordStore.AreEquivalent(Template(Tags("t1", "t2")), Template(Tags("t2", "t1"))));
		// Children with no key keep their order, and so do keyed children the rules keep in order.
		Assert.False(LayeredRecordStore.AreEquivalent(Template(Skills("s1", "s2")), Template(Skills("s2", "s1")), kindRules));
		Assert.False(LayeredRecordStore.AreEquivalent(Template(Indices("1", "2")), Template(Indices("2", "1")), kindRules));
		Assert.False(LayeredRecordStore.AreEquivalent(Template(Tags("t1", "t2")), Template(Tags("t1", "t3")), kindRules));
	}

	[Fact]
	public void Progression_ReorderedSubClasses_StillConflict()
	{
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/Progressions/Progressions.lsx", Progression("p1", "s1", "s2"));
		var a = TestFileSource.Mod("A").Add("Public/A/Progressions/Progressions.lsx", Progression("p1", "s2", "s1"));
		var b = TestFileSource.Mod("B").Add("Public/B/Progressions/Progressions.lsx", Progression("p1", "s1", "s2", "s3"));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { vanilla }, new[] { a, b }).FindConflicts());

		Assert.Equal(new[] { "A-uuid", "B-uuid" }, conflict.Contenders.Select(x => x.ModUUID));
	}

	[Fact]
	public void Race_MergedIntoRowsIgnored_ReplacementsConflict()
	{
		string Races(string uuid, string extra) => "<save><region id=\"Races\"><node id=\"root\"><children><node id=\"Race\">" +
			$"<attribute id=\"Name\" type=\"FixedString\" value=\"Elf\"/><attribute id=\"UUID\" type=\"guid\" value=\"{uuid}\"/>{extra}" +
			"</node></children></node></region></save>";
		string Color(string guid) => $"<children><node id=\"EyeColors\"><attribute id=\"Object\" type=\"guid\" value=\"{guid}\"/></node></children>";
		var vanilla = TestFileSource.BaseGame("Shared").Add("Public/Shared/Races/Races.lsx", Races("r1", Color("c0")));
		var a = TestFileSource.Mod("A").Add("Public/A/Races/Races.lsx", Races("r1", Color("c1")));
		var b = TestFileSource.Mod("B").Add("Public/B/Races/Races.lsx", Races("r1", Color("c2")));
		var additive = "<attribute id=\"MergedInto\" type=\"guid\" value=\"r1\"/>";
		var c = TestFileSource.Mod("C").Add("Public/C/Races/Races.lsx", Races("r9", additive));
		var d = TestFileSource.Mod("D").Add("Public/D/Races/Races.lsx", Races("r9", additive));

		var conflict = Assert.Single(new LayeredRecordStore(new[] { vanilla }, new[] { a, c, b, d }).FindConflicts());

		Assert.Equal("Race:r1", conflict.RecordId);
		Assert.Equal("c0", conflict.Base.Children.Single().Key);
		Assert.Equal(new[] { "c1", "c2" }, conflict.Contenders.Select(x => x.Record.Children.Single().Key));
	}

	[Fact]
	public void EquipmentAndItemCombos_Conflict()
	{
		var a = TestFileSource.Mod("A")
			.Add("Public/A/Stats/Generated/Equipment.txt", "new equipment \"EQP_X\"\r\nadd equipmentgroup\r\nadd equipment entry \"A\"\r\n\r\n")
			.Add("Public/A/Stats/Generated/ItemCombos.txt", "new ItemCombination \"Combo\"\r\ndata \"Object 1\" \"A\"\r\n\r\n");
		var b = TestFileSource.Mod("B")
			.Add("Public/B/Stats/Generated/Equipment.txt", "new equipment \"EQP_X\"\r\nadd equipmentgroup\r\nadd equipment entry \"B\"\r\n\r\n")
			.Add("Public/B/Stats/Generated/ItemCombos.txt", "new ItemCombination \"Combo\"\r\ndata \"Object 1\" \"B\"\r\n\r\n");

		var conflicts = new LayeredRecordStore(null, new[] { a, b }).FindConflicts();

		Assert.Equal(new[] { "Equipment:EQP_X", "ItemCombo:Combo" }, conflicts.Select(x => x.RecordId));
	}
}
