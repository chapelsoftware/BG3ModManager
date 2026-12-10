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
			.Add("Localization/English/english.loca", LocaXmlTests.Loca)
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
}
