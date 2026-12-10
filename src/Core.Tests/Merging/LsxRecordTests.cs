using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class LsxRecordTests
{
	public const string ProgressionsPath = "Public/TestMod/Progressions/Progressions.lsx";

	// Hand-written in the layout of the game's own Progressions.lsx (4-space indents, CRLF, sorted attributes).
	public static readonly string Progressions = String.Join("\r\n", new string[]
	{
		"<?xml version=\"1.0\" encoding=\"UTF-8\"?>",
		"<save>",
		"    <version major=\"4\" minor=\"8\" revision=\"0\" build=\"10\"/>",
		"    <region id=\"Progressions\">",
		"        <node id=\"root\">",
		"            <children>",
		"                <node id=\"Progression\">",
		"                    <attribute id=\"Boosts\" type=\"LSString\" value=\"ActionResource(Rage,1,0)\"/>",
		"                    <attribute id=\"Level\" type=\"uint8\" value=\"3\"/>",
		"                    <attribute id=\"Name\" type=\"LSString\" value=\"Barbarian\"/>",
		"                    <attribute id=\"ProgressionType\" type=\"uint8\" value=\"0\"/>",
		"                    <attribute id=\"TableUUID\" type=\"guid\" value=\"11111111-0000-0000-0000-000000000001\"/>",
		"                    <attribute id=\"UUID\" type=\"guid\" value=\"aaaaaaaa-0000-0000-0000-000000000003\"/>",
		"                    <children>",
		"                        <node id=\"SubClasses\">",
		"                            <children>",
		"                                <node id=\"SubClass\">",
		"                                    <attribute id=\"Object\" type=\"guid\" value=\"bbbbbbbb-0000-0000-0000-000000000001\"/>",
		"                                </node>",
		"                                <node id=\"SubClass\">",
		"                                    <attribute id=\"Object\" type=\"guid\" value=\"BBBBBBBB-0000-0000-0000-000000000002\"/>",
		"                                </node>",
		"                            </children>",
		"                        </node>",
		"                    </children>",
		"                </node>",
		"                <node id=\"Progression\">",
		"                    <attribute id=\"Level\" type=\"uint8\" value=\"5\"/>",
		"                    <attribute id=\"Name\" type=\"LSString\" value=\"TestPath\"/>",
		"                    <attribute id=\"PassivesAdded\" type=\"LSString\" value=\"A;B\"/>",
		"                    <attribute id=\"Selectors\" type=\"LSString\" value=\"AddSpells(cccccccc-0000-0000-0000-000000000001)\"/>",
		"                    <attribute id=\"UUID\" type=\"guid\" value=\"aaaaaaaa-0000-0000-0000-000000000005\"/>",
		"                </node>",
		"            </children>",
		"        </node>",
		"    </region>",
		"</save>",
		""
	});

	public static readonly string ClassDescriptions = String.Join("\r\n", new string[]
	{
		"<?xml version=\"1.0\" encoding=\"UTF-8\"?>",
		"<save>",
		"    <version major=\"4\" minor=\"8\" revision=\"0\" build=\"10\"/>",
		"    <region id=\"ClassDescriptions\">",
		"        <node id=\"root\">",
		"            <children>",
		"                <node id=\"ClassDescription\">",
		"                    <attribute id=\"BaseHp\" type=\"int32\" value=\"12\"/>",
		"                    <attribute id=\"Description\" type=\"TranslatedString\" handle=\"h00000000g0000g0000g0000g000000000001\" version=\"10\"/>",
		"                    <attribute id=\"Name\" type=\"FixedString\" value=\"Tester &amp; &quot;Co&quot;\"/>",
		"                    <attribute id=\"UUID\" type=\"guid\" value=\"dddddddd-0000-0000-0000-000000000001\"/>",
		"                    <children>",
		"                        <node id=\"Tags\">",
		"                            <attribute id=\"Object\" type=\"guid\" value=\"eeeeeeee-0000-0000-0000-000000000001\"/>",
		"                        </node>",
		"                    </children>",
		"                </node>",
		"            </children>",
		"        </node>",
		"    </region>",
		"</save>",
		""
	});

	[Fact]
	public void Read_Progressions()
	{
		var records = LsxRecordReader.Read(Progressions, ProgressionsPath);

		Assert.Equal(2, records.Count);
		var record = records[0];
		Assert.Equal(MergeRecordKind.Progression, record.Kind);
		Assert.Equal("aaaaaaaa-0000-0000-0000-000000000003", record.Key);
		Assert.Equal("Progression", record.Type);
		Assert.Equal("Progressions", record.Region);
		Assert.Equal(ProgressionsPath, record.SourcePath);
		Assert.Equal("3", record.GetValue("Level"));
		Assert.Equal("uint8", record.GetField("Level").ValueType);

		var subClasses = Assert.Single(record.Children);
		Assert.Equal("SubClasses", subClasses.Id);
		Assert.Equal("", subClasses.Key);
		Assert.Equal(new[] { "bbbbbbbb-0000-0000-0000-000000000001", "bbbbbbbb-0000-0000-0000-000000000002" }, subClasses.Children.Select(x => x.Key));
		// The key is normalized but the value is kept as written.
		Assert.Equal("BBBBBBBB-0000-0000-0000-000000000002", subClasses.Children[1].Fields[0].Value);
	}

	[Fact]
	public void Read_ClassDescriptionHandlesTranslatedStringAndTags()
	{
		var record = Assert.Single(LsxRecordReader.Read(ClassDescriptions, "Public/TestMod/ClassDescriptions/ClassDescriptions.lsx"));

		Assert.Equal(MergeRecordKind.ClassDescription, record.Kind);
		Assert.Equal("h00000000g0000g0000g0000g000000000001;10", record.GetValue("Description"));
		Assert.Equal("TranslatedString", record.GetField("Description").ValueType);
		Assert.Equal("Tester & \"Co\"", record.GetValue("Name"));
		var tag = Assert.Single(record.Children);
		Assert.Equal("Tags", tag.Id);
		Assert.Equal("eeeeeeee-0000-0000-0000-000000000001", tag.Key);
	}

	[Theory]
	[InlineData("SpellLists", "SpellList", "Spells")]
	[InlineData("PassiveLists", "PassiveList", "Passives")]
	[InlineData("SkillLists", "SkillList", "Skills")]
	[InlineData("AbilityLists", "AbilityList", "Abilities")]
	[InlineData("EquipmentLists", "EquipmentList", "Items")]
	public void Read_ListsAreKindList(string region, string nodeId, string listField)
	{
		var xml = $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><save><version major=\"4\" minor=\"7\" revision=\"1\" build=\"0\"/><region id=\"{region}\"><node id=\"root\"><children>" +
			$"<node id=\"{nodeId}\"><attribute id=\"{listField}\" type=\"LSString\" value=\"X;Y\"/><attribute id=\"Name\" type=\"FixedString\" value=\"Test\"/><attribute id=\"UUID\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000000\"/></node>" +
			"</children></node></region></save>";

		var record = Assert.Single(LsxRecordReader.Read(xml, $"Public/TestMod/Lists/{region}.lsx"));

		Assert.Equal(MergeRecordKind.List, record.Kind);
		Assert.Equal(nodeId, record.Type);
		Assert.Equal(region, record.Region);
		Assert.Equal("X;Y", record.GetValue(listField));
	}

	[Theory]
	[InlineData("Feats", "Feat", MergeRecordKind.Feat)]
	[InlineData("ActionResourceDefinitions", "ActionResourceDefinition", MergeRecordKind.ActionResource)]
	public void Read_OtherTables(string region, string nodeId, MergeRecordKind kind)
	{
		var xml = $"<save><region id=\"{region}\"><node id=\"root\"><children><node id=\"{nodeId}\"><attribute id=\"UUID\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000000\"/></node></children></node></region></save>";

		var record = Assert.Single(LsxRecordReader.Read(xml, "x.lsx"));

		Assert.Equal(kind, record.Kind);
	}

	[Fact]
	public void Read_SkipsUnsupportedRegionsNodesWithoutUuidAndOtherNodeIds()
	{
		var xml = "<save>" +
			"<region id=\"ProgressionDescriptions\"><node id=\"root\"><children><node id=\"ProgressionDescription\"><attribute id=\"UUID\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000000\"/></node></children></node></region>" +
			"<region id=\"SpellLists\"><node id=\"root\"><children>" +
			"<node id=\"SpellList\"><attribute id=\"Spells\" type=\"LSString\" value=\"X\"/></node>" +
			"<node id=\"Other\"><attribute id=\"UUID\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000001\"/></node>" +
			"</children></node></region></save>";

		Assert.Empty(LsxRecordReader.Read(xml, "x.lsx"));
	}

	[Fact]
	public void Read_EmptyRootAndBadXmlGiveNoRecords()
	{
		var empty = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<save>\r\n    <version major=\"4\" minor=\"0\" revision=\"9\" build=\"319\"/>\r\n    <region id=\"Feats\">\r\n        <node id=\"root\"/>\r\n    </region>\r\n</save>\r\n";

		Assert.Empty(LsxRecordReader.Read(empty, "x.lsx"));
		Assert.Empty(LsxRecordReader.Read("<save><region", "x.lsx"));
		Assert.Empty(LsxRecordReader.Read(null, "x.lsx"));
	}

	[Fact]
	public void Read_LsLibStyleTabsAndSpacesBeforeSlash()
	{
		// LSLib writes tabs and " />"; mods converted from LSF look like this.
		var xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<save>\n\t<version major=\"4\" minor=\"0\" revision=\"9\" build=\"331\" lslib_meta=\"v1,bswap_guids\" />\n\t<region id=\"SpellLists\">\n\t\t<node id=\"root\">\n\t\t\t<children>\n" +
			"\t\t\t\t<node id=\"SpellList\" key=\"UUID\">\n\t\t\t\t\t<attribute id=\"Spells\" type=\"LSString\" value=\"\" />\n\t\t\t\t\t<attribute id=\"UUID\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000000\" />\n\t\t\t\t</node>\n" +
			"\t\t\t</children>\n\t\t</node>\n\t</region>\n</save>\n";

		var record = Assert.Single(LsxRecordReader.Read(xml, "x.lsx"));

		Assert.Equal("", record.GetValue("Spells"));
		Assert.Equal("4.0.9.331", LsxRecordReader.ReadVersion(xml));
	}

	[Fact]
	public void RoundTrip_GameLayoutIsUnchanged()
	{
		var progressions = LsxRecordReader.Read(Progressions, ProgressionsPath);
		var classDescriptions = LsxRecordReader.Read(ClassDescriptions, "x.lsx");

		Assert.Equal(Progressions, LsxRecordWriter.Write("Progressions", progressions, "4.8.0.10"));
		Assert.Equal(ClassDescriptions, LsxRecordWriter.Write("ClassDescriptions", classDescriptions));
	}

	[Fact]
	public void Write_SortsAttributesAndReadsBackTheSame()
	{
		var record = new MergeRecord { Kind = MergeRecordKind.Feat, Key = "k", Type = "Feat", Region = "Feats" };
		record.Fields.Add(new MergeField { Name = "UUID", ValueType = "guid", Value = "k" });
		record.Fields.Add(new MergeField { Name = "Name", ValueType = "FixedString", Value = "Line\r\nBreak\t<&>" });
		record.Fields.Add(new MergeField { Name = "DisplayName", ValueType = "TranslatedString", Value = "h1;2" });

		var xml = LsxRecordWriter.Write("Feats", new[] { record });
		var back = Assert.Single(LsxRecordReader.Read(xml, "x.lsx"));

		Assert.True(xml.IndexOf("\"DisplayName\"") < xml.IndexOf("\"Name\"") && xml.IndexOf("\"Name\"") < xml.IndexOf("\"UUID\""));
		Assert.Contains("handle=\"h1\" version=\"2\"", xml);
		Assert.Equal("Line\r\nBreak\t<&>", back.GetValue("Name"));
		Assert.Equal("h1;2", back.GetValue("DisplayName"));
	}

	[Fact]
	public void VectorAttributeRoundTrips()
	{
		var xml = "<save><region id=\"Feats\"><node id=\"root\"><children><node id=\"Feat\">" +
			"<attribute id=\"Color\" type=\"fvec4\"><float4 x=\"1\" y=\"2\" z=\"3\" w=\"4\"/></attribute>" +
			"<attribute id=\"UUID\" type=\"guid\" value=\"12345678-0000-0000-0000-000000000000\"/></node></children></node></region></save>";

		var record = Assert.Single(LsxRecordReader.Read(xml, "x.lsx"));
		var back = Assert.Single(LsxRecordReader.Read(LsxRecordWriter.Write("Feats", new[] { record }), "x.lsx"));

		Assert.Equal("<float4 x=\"1\" y=\"2\" z=\"3\" w=\"4\" />", record.GetValue("Color"));
		Assert.Equal(record.GetValue("Color"), back.GetValue("Color"));
	}

	[Fact]
	public void Write_EmptyRecordsGivesEmptyRoot()
	{
		var xml = LsxRecordWriter.Write("Feats", new MergeRecord[0]);

		Assert.Contains("        <node id=\"root\"/>\r\n", xml);
	}
}
