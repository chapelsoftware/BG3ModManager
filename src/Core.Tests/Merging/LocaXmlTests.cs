using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class LocaXmlTests
{
	// Laid out like LSLib's loca XML.
	public static readonly string Loca = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
		"<contentList>\r\n" +
		"\t<content contentuid=\"h00000000g0000g0000g0000g000000000001\" version=\"1\">Plain text</content>\r\n" +
		"\t<content contentuid=\"h00000000g0000g0000g0000g000000000002\" version=\"7\">&lt;LSTag Type=\"Spell\" Tooltip=\"Fireball\"&gt;Fireball&lt;/LSTag&gt; &amp; more</content>\r\n" +
		"\t<content contentuid=\"h00000000g0000g0000g0000g000000000003\" version=\"1\"></content>\r\n" +
		"</contentList>\r\n";

	[Fact]
	public void Read_ParsesHandles()
	{
		var records = LocaXmlReader.Read(Loca, "Localization/English/test.loca");

		Assert.Equal(3, records.Count);
		var record = records[1];
		Assert.Equal(MergeRecordKind.LocaHandle, record.Kind);
		Assert.Equal("h00000000g0000g0000g0000g000000000002", record.Key);
		Assert.Equal("", record.Type);
		Assert.Equal("Localization/English/test.loca", record.SourcePath);
		Assert.Equal("<LSTag Type=\"Spell\" Tooltip=\"Fireball\">Fireball</LSTag> & more", record.GetValue(LocaXmlReader.TextField));
		Assert.Equal("7", record.GetValue(LocaXmlReader.VersionField));
		Assert.Equal(new[] { "Text", "Version" }, record.Fields.Select(x => x.Name));
		Assert.Equal("", records[2].GetValue(LocaXmlReader.TextField));
	}

	[Fact]
	public void RoundTrip_IsUnchanged()
	{
		var records = LocaXmlReader.Read(Loca, "x.xml");

		Assert.Equal(Loca, LocaXmlWriter.Write(records));
	}

	[Fact]
	public void Read_MissingVersionDefaultsToOneAndWhitespaceIsKept()
	{
		var xml = "<contentList><content contentuid=\"h1\">  Two spaces\nand a line </content><content version=\"2\">no handle</content></contentList>";

		var record = Assert.Single(LocaXmlReader.Read(xml, "x.xml"));

		Assert.Equal("1", record.GetValue(LocaXmlReader.VersionField));
		Assert.Equal("  Two spaces\nand a line ", record.GetValue(LocaXmlReader.TextField));
	}

	[Fact]
	public void Write_CarriageReturnSurvivesReadingBack()
	{
		var record = new MergeRecord { Kind = MergeRecordKind.LocaHandle, Key = "h1" };
		record.Fields.Add(new MergeField { Name = LocaXmlReader.TextField, Value = "a\r\nb" });

		var back = Assert.Single(LocaXmlReader.Read(LocaXmlWriter.Write(new[] { record }), "x.xml"));

		Assert.Equal("a\r\nb", back.GetValue(LocaXmlReader.TextField));
		Assert.Equal("1", back.GetValue(LocaXmlReader.VersionField));
	}

	[Fact]
	public void Read_BadXmlGivesNoRecords()
	{
		Assert.Empty(LocaXmlReader.Read("<contentList><content", "x.xml"));
		Assert.Empty(LocaXmlReader.Read(null, "x.xml"));
	}
}
