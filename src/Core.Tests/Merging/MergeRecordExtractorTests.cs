using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class MergeRecordExtractorTests
{
	[Theory]
	[InlineData("Public/MyMod/Stats/Generated/Data/Spell_Target.txt", MergeRecordKind.StatsEntry)]
	[InlineData("public\\mymod\\stats\\generated\\data\\Passive.TXT", MergeRecordKind.StatsEntry)]
	[InlineData("/Public/MyMod/Progressions/Progressions.lsx", MergeRecordKind.Progression)]
	[InlineData("Public/MyMod/Progressions/Progressions.lsf", MergeRecordKind.Progression)]
	[InlineData("Public/MyMod/Lists/SpellLists.lsx", MergeRecordKind.List)]
	[InlineData("Public/MyMod/Lists/Sub/PassiveLists.lsf", MergeRecordKind.List)]
	[InlineData("Public/MyMod/ClassDescriptions/ClassDescriptions.lsx", MergeRecordKind.ClassDescription)]
	[InlineData("Public/MyMod/Feats/Feats.lsx", MergeRecordKind.Feat)]
	[InlineData("Public/MyMod/ActionResourceDefinitions/ActionResourceDefinitions.lsx", MergeRecordKind.ActionResource)]
	[InlineData("Localization/English/MyMod.loca", MergeRecordKind.LocaHandle)]
	[InlineData("Localization/English/MyMod.loca.xml", MergeRecordKind.LocaHandle)]
	[InlineData("Localization/English/Sub/english.xml", MergeRecordKind.LocaHandle)]
	public void GetKind_RelevantPaths(string path, MergeRecordKind kind)
	{
		Assert.Equal(kind, MergeRecordExtractor.GetKind(path));
	}

	[Theory]
	[InlineData("Public/MyMod/Stats/Generated/TreasureTable.txt")]
	[InlineData("Public/MyMod/Stats/Generated/Equipment.txt")]
	[InlineData("Public/MyMod/Stats/Generated/Data/Crimes.lsx")]
	[InlineData("Public/MyMod/Stats/Generated/Data/Sub/Armor.txt")]
	[InlineData("Public/MyMod/RootTemplates/_merged.lsf")]
	[InlineData("Localization/French/MyMod.loca")]
	[InlineData("Mods/MyMod/meta.lsx")]
	[InlineData("Public/MyMod/Lists/readme.md")]
	public void GetKind_IgnoredPaths(string path)
	{
		Assert.Null(MergeRecordExtractor.GetKind(path));
		Assert.False(MergeRecordExtractor.IsRelevantPath(path));
	}

	[Fact]
	public void Extract_ReadsAllKindsAndSkipsMergedIntoRows()
	{
		var source = TestFileSource.Mod("A")
			.Add("Mods/A/meta.lsx", "<save/>")
			.Add("Public/A/Stats/Generated/Data/Passive.txt", "new entry \"P\"\ntype \"PassiveData\"\ndata \"Boosts\" \"X\"\n")
			.Add("Public/A/Progressions/Progressions.lsx", LsxRecordTests.Progressions)
			.Add("Public/A/Lists/SpellLists.lsx", SpellListsWithMergedInto)
			.Add("Localization/English/a.loca", LocaXmlTests.Loca);

		var records = MergeRecordExtractor.Extract(source);
		var all = MergeRecordExtractor.Extract(source, includeAdditive: true);

		Assert.Equal(1, records.Count(x => x.Kind == MergeRecordKind.StatsEntry));
		Assert.Equal(2, records.Count(x => x.Kind == MergeRecordKind.Progression));
		Assert.Equal(3, records.Count(x => x.Kind == MergeRecordKind.LocaHandle));
		var list = Assert.Single(records, x => x.Kind == MergeRecordKind.List);
		Assert.Equal("12345678-0000-0000-0000-000000000001", list.Key);
		var additive = Assert.Single(all, MergeRecordExtractor.IsAdditive);
		Assert.Equal("12345678-0000-0000-0000-000000000002", additive.Key);
	}

	[Fact]
	public void GetRelevantPaths_SortsSharedBeforeSharedDev()
	{
		var source = TestFileSource.BaseGame("Shared")
			.Add("Public/SharedDev/Stats/Generated/Data/Passive.txt", "")
			.Add("Public/Shared/Stats/Generated/Data/Passive.txt", "")
			.Add("Public/GustavX/Stats/Generated/Data/Passive.txt", "")
			.Add("Public/GustavDev/Stats/Generated/Data/Passive.txt", "")
			.Add("Public/Gustav/Stats/Generated/Data/Passive.txt", "");

		var paths = MergeRecordExtractor.GetRelevantPaths(source);

		Assert.Equal(new[] { "Gustav", "GustavDev", "GustavX", "Shared", "SharedDev" }, paths.Select(x => x.Split('/')[1]));
	}

	[Fact]
	public void ReadFile_UnreadableFileGivesNoRecords()
	{
		Assert.Empty(MergeRecordExtractor.ReadFile("Public/A/Lists/SpellLists.lsf", null));
	}

	public static readonly string SpellListsWithMergedInto = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><save><version major=\"4\" minor=\"8\" revision=\"0\" build=\"0\"/><region id=\"SpellLists\"><node id=\"root\"><children>" +
		"<node id=\"SpellList\"><attribute id=\"Name\" type=\"FixedString\" value=\"Replacing\"/><attribute id=\"Spells\" type=\"LSString\" value=\"X\"/><attribute id=\"UUID\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000001\"/></node>" +
		"<node id=\"SpellList\"><attribute id=\"MergedInto\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000001\"/><attribute id=\"Spells\" type=\"LSString\" value=\"Y\"/><attribute id=\"UUID\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000002\"/></node>" +
		"</children></node></region></save>";
}
