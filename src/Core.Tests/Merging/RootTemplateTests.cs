using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class RootTemplateTests
{
	// Hand-written in the layout LSLib converts a mod's _merged.lsf to.
	public static readonly string LsLibStyle = String.Join("\n", new string[]
	{
		"<?xml version=\"1.0\" encoding=\"utf-8\"?>",
		"<save>",
		"\t<version major=\"4\" minor=\"0\" revision=\"9\" build=\"328\" lslib_meta=\"v1,bswap_guids\" />",
		"\t<region id=\"Templates\">",
		"\t\t<node id=\"Templates\">",
		"\t\t\t<children>",
		"\t\t\t\t<node id=\"GameObjects\">",
		"\t\t\t\t\t<attribute id=\"DisplayName\" type=\"TranslatedString\" handle=\"h00000000g0000g0000g0000g000000000001\" version=\"1\" />",
		"\t\t\t\t\t<attribute id=\"MapKey\" type=\"FixedString\" value=\"C56BBF29-0000-0000-0000-000000000001\" />",
		"\t\t\t\t\t<attribute id=\"Name\" type=\"LSString\" value=\"ARM_Test_Body\" />",
		"\t\t\t\t\t<attribute id=\"Offset\" type=\"fvec3\" value=\"0 0.5 0\" />",
		"\t\t\t\t\t<attribute id=\"Type\" type=\"FixedString\" value=\"item\" />",
		"\t\t\t\t\t<children>",
		"\t\t\t\t\t\t<node id=\"Equipment\">",
		"\t\t\t\t\t\t\t<children>",
		"\t\t\t\t\t\t\t\t<node id=\"LongHair\" />",
		"\t\t\t\t\t\t\t\t<node id=\"ParentRace\">",
		"\t\t\t\t\t\t\t\t\t<children>",
		"\t\t\t\t\t\t\t\t\t\t<node id=\"Object\" key=\"MapKey\">",
		"\t\t\t\t\t\t\t\t\t\t\t<attribute id=\"MapKey\" type=\"guid\" value=\"f07faafa-0000-0000-0000-000000000001\" />",
		"\t\t\t\t\t\t\t\t\t\t\t<attribute id=\"MapValue\" type=\"guid\" value=\"00000000-0000-0000-0000-000000000000\" />",
		"\t\t\t\t\t\t\t\t\t\t</node>",
		"\t\t\t\t\t\t\t\t\t</children>",
		"\t\t\t\t\t\t\t\t</node>",
		"\t\t\t\t\t\t\t</children>",
		"\t\t\t\t\t\t</node>",
		"\t\t\t\t\t\t<node id=\"Tags\">",
		"\t\t\t\t\t\t\t<children>",
		"\t\t\t\t\t\t\t\t<node id=\"Tag\">",
		"\t\t\t\t\t\t\t\t\t<attribute id=\"Object\" type=\"guid\" value=\"eeeeeeee-0000-0000-0000-000000000001\" />",
		"\t\t\t\t\t\t\t\t</node>",
		"\t\t\t\t\t\t\t</children>",
		"\t\t\t\t\t\t</node>",
		"\t\t\t\t\t\t<node id=\"Skill\">",
		"\t\t\t\t\t\t\t<attribute id=\"AIFlags\" type=\"uint8\" value=\"0\" />",
		"\t\t\t\t\t\t</node>",
		"\t\t\t\t\t\t<node id=\"\">",
		"\t\t\t\t\t\t\t<attribute id=\"Object\" type=\"FixedString\" value=\"Array_Item\" />",
		"\t\t\t\t\t\t</node>",
		"\t\t\t\t\t</children>",
		"\t\t\t\t</node>",
		"\t\t\t\t<node id=\"GameObjects\">",
		"\t\t\t\t\t<attribute id=\"MapKey\" type=\"FixedString\" value=\"c56bbf29-0000-0000-0000-000000000002\" />",
		"\t\t\t\t\t<attribute id=\"Type\" type=\"FixedString\" value=\"character\" />",
		"\t\t\t\t</node>",
		"\t\t\t</children>",
		"\t\t</node>",
		"\t</region>",
		"</save>",
		""
	});

	[Fact]
	public void Read_GameObjectsKeyedByMapKey()
	{
		var records = LsxRecordReader.Read(LsLibStyle, "Public/A/RootTemplates/_merged.lsf");

		Assert.Equal(2, records.Count);
		var record = records[0];
		Assert.Equal(MergeRecordKind.RootTemplate, record.Kind);
		Assert.Equal("c56bbf29-0000-0000-0000-000000000001", record.Key);
		Assert.Equal("GameObjects", record.Type);
		Assert.Equal("Templates", record.Region);
		Assert.Equal("item", record.GetValue("Type"));
		Assert.Equal("0 0.5 0", record.GetValue("Offset"));
		Assert.Equal("h00000000g0000g0000g0000g000000000001;1", record.GetValue("DisplayName"));

		Assert.Equal(new[] { "Equipment", "Tags", "Skill", "" }, record.Children.Select(x => x.Id));
		var mapEntry = record.Children[0].Children[1].Children.Single();
		Assert.Equal("Object", mapEntry.Id);
		Assert.Equal("MapKey", mapEntry.KeyAttribute);
		Assert.Equal("f07faafa-0000-0000-0000-000000000001", mapEntry.Key);
		Assert.Equal("eeeeeeee-0000-0000-0000-000000000001", record.Children[1].Children.Single().Key);
		Assert.Equal("", record.Children[2].Key);
		Assert.Equal("array_item", record.Children[3].Key);
	}

	[Fact]
	public void Write_UsesTemplatesRootAndLsLibMetaAndKeepsNodeKeys()
	{
		var records = LsxRecordReader.Read(LsLibStyle, "x.lsf");
		var table = LsxTableRules.GetTableByRegion("Templates");

		var xml = LsxRecordWriter.Write(table, records);
		var back = LsxRecordReader.Read(xml, "x.lsf");

		Assert.Contains("<version major=\"4\" minor=\"0\" revision=\"9\" build=\"328\" lslib_meta=\"v1,bswap_guids\"/>", xml);
		Assert.Contains("        <node id=\"Templates\">\r\n", xml);
		Assert.Contains("<node id=\"Object\" key=\"MapKey\">", xml);
		Assert.Contains("<node id=\"\">", xml);
		Assert.Equal(records.Count, back.Count);
		for (var i = 0; i < records.Count; i++)
		{
			Assert.True(LayeredRecordStore.AreEquivalent(records[i], back[i]));
		}
		Assert.Equal("MapKey", back[0].Children[0].Children[1].Children[0].KeyAttribute);
	}

	[Fact]
	public void Read_IdFilterSkipsOtherTemplates()
	{
		var records = LsxRecordReader.Read(LsLibStyle, "x.lsf", x => x == "RootTemplate:c56bbf29-0000-0000-0000-000000000002");

		Assert.Equal("character", Assert.Single(records).GetValue("Type"));
	}
}
