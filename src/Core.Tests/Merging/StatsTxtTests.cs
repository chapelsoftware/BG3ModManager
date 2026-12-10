using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class StatsTxtTests
{
	private const string SourcePath = "Public/TestMod/Stats/Generated/Data/Passive.txt";

	// Hand-written in the layout of Larian's files: CRLF, blank line after each entry.
	private const string LarianStyle =
		"new entry \"Test_Passive\"\r\n" +
		"type \"PassiveData\"\r\n" +
		"data \"Properties\" \"IsHidden\"\r\n" +
		"data \"Boosts\" \"Ability(Strength, 1)\"\r\n" +
		"\r\n" +
		"new entry \"Test_Weapon\"\r\n" +
		"type \"Weapon\"\r\n" +
		"using \"WPN_Test_Base\"\r\n" +
		"data \"RootTemplate\" \"2b84b073-0000-4a33-814f-73a18b392282\"\r\n" +
		"data \"WeaponFunctors\" \"DealDamage(1d4, Radiant,Magical)\"\r\n" +
		"\r\n";

	[Fact]
	public void Read_ParsesEntries()
	{
		var records = StatsTxtReader.Read(LarianStyle, SourcePath);

		Assert.Equal(2, records.Count);
		var passive = records[0];
		Assert.Equal(MergeRecordKind.StatsEntry, passive.Kind);
		Assert.Equal("Test_Passive", passive.Key);
		Assert.Equal("PassiveData", passive.Type);
		Assert.Equal("", passive.Using);
		Assert.Equal(SourcePath, passive.SourcePath);
		Assert.Equal(new[] { "Properties", "Boosts" }, passive.Fields.Select(x => x.Name));
		Assert.Equal("Ability(Strength, 1)", passive.GetValue("Boosts"));
		Assert.Equal("", passive.Fields[0].ValueType);

		var weapon = records[1];
		Assert.Equal("Weapon", weapon.Type);
		Assert.Equal("WPN_Test_Base", weapon.Using);
		Assert.Equal("DealDamage(1d4, Radiant,Magical)", weapon.GetValue("WeaponFunctors"));
	}

	[Fact]
	public void RoundTrip_LarianStyleIsUnchanged()
	{
		var records = StatsTxtReader.Read(LarianStyle, SourcePath);

		Assert.Equal(LarianStyle, StatsTxtWriter.Write(records));
	}

	[Fact]
	public void Read_ToleratesLfCommentsWhitespaceAndNoTrailingNewline()
	{
		// Mods often use LF, indents, tabs and no blank line at the end.
		var text = "﻿// A comment\n" +
			"new entry \"A\"\n" +
			"  type \"SpellData\"\n" +
			"\t// another comment\n" +
			"data\t\"SpellType\"\t\"Target\"\n" +
			"data \"Empty\" \"\"\n" +
			"new entry \"B\"\n" +
			"type \"SpellData\"\n" +
			"data \"Level\" \"1\"";

		var records = StatsTxtReader.Read(text, SourcePath);

		Assert.Equal(new[] { "A", "B" }, records.Select(x => x.Key));
		Assert.Equal("SpellData", records[0].Type);
		Assert.Equal("Target", records[0].GetValue("SpellType"));
		Assert.Equal("", records[0].GetValue("Empty"));
		Assert.Equal("1", records[1].GetValue("Level"));
	}

	[Fact]
	public void Read_SkipsOtherBlocks()
	{
		// Data.txt key lines, ItemColor/BloodTypes/namegroup blocks and treasure tables share the folder.
		var text = "key \"ThrowDistanceMin\",\"3\"\r\n\r\n" +
			"new itemcolor \"Gold\",\"e2bb00\",\"8b6d00\",\"ffdb7c\"\r\n\r\n" +
			"new entry \"Real\"\r\n" +
			"type \"Object\"\r\n" +
			"data \"Weight\" \"1\"\r\n\r\n" +
			"new namegroup \"Club\"\r\n" +
			"add name \"h6e15582eg0000g4894gbf01gf058808fd97d:1:Club\",\"\"\r\n" +
			"data \"Stray\" \"Not part of Real\"\r\n\r\n" +
			"new treasuretable \"Empty\"\r\n" +
			"new subtable \"0,1\"\r\n" +
			"object category \"I_Gold\",1,0,0,0,0,0,0,0\r\n";

		var records = StatsTxtReader.Read(text, SourcePath);

		var record = Assert.Single(records);
		Assert.Equal("Real", record.Key);
		Assert.Equal(new[] { "Weight" }, record.Fields.Select(x => x.Name));
	}

	[Fact]
	public void Read_UnknownLinesInsideEntryAreIgnored()
	{
		var text = "new entry \"A\"\ntype \"Armor\"\nsomething odd here\ndata \"ArmorClass\" \"12\"\n";

		var record = Assert.Single(StatsTxtReader.Read(text, SourcePath));

		Assert.Equal("12", record.GetValue("ArmorClass"));
		Assert.Single(record.Fields);
	}

	[Fact]
	public void Read_DuplicateFieldKeepsLastValueInFirstPosition()
	{
		var text = "new entry \"A\"\ntype \"Armor\"\ndata \"X\" \"1\"\ndata \"Y\" \"2\"\ndata \"X\" \"3\"\n";

		var record = Assert.Single(StatsTxtReader.Read(text, SourcePath));

		Assert.Equal(new[] { "X", "Y" }, record.Fields.Select(x => x.Name));
		Assert.Equal("3", record.GetValue("X"));
	}

	[Fact]
	public void Read_ValueWithQuotesReadsToLastQuote()
	{
		var text = "new entry \"A\"\ntype \"SpellData\"\ndata \"TooltipDamageList\" \"DealDamage(1d6,\"Fire\")\"\n";

		var record = Assert.Single(StatsTxtReader.Read(text, SourcePath));

		Assert.Equal("DealDamage(1d6,\"Fire\")", record.GetValue("TooltipDamageList"));
	}

	[Fact]
	public void Read_EmptyOrNullTextGivesNoRecords()
	{
		Assert.Empty(StatsTxtReader.Read(null, SourcePath));
		Assert.Empty(StatsTxtReader.Read("", SourcePath));
	}

	[Fact]
	public void Write_OmitsEmptyTypeAndUsing()
	{
		var record = new MergeRecord { Kind = MergeRecordKind.StatsEntry, Key = "A" };
		record.Fields.Add(new MergeField { Name = "X", Value = "1" });

		Assert.Equal("new entry \"A\"\r\ndata \"X\" \"1\"\r\n\r\n", StatsTxtWriter.Write(new[] { record }));
	}

	[Fact]
	public void Write_SpellTypeAndStatusTypeComeBeforeUsing()
	{
		// As in Larian's spell and status files.
		var text = "new entry \"Shout_Test\"\r\ntype \"SpellData\"\r\ndata \"SpellType\" \"Shout\"\r\nusing \"Shout_Parent\"\r\ndata \"Level\" \"1\"\r\n\r\n";

		var records = StatsTxtReader.Read(text, SourcePath);

		Assert.Equal(new[] { "SpellType", "Level" }, records[0].Fields.Select(x => x.Name));
		Assert.Equal(text, StatsTxtWriter.Write(records));
	}
}
