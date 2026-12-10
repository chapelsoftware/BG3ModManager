using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class TreasureTableTests
{
	// Hand-written in the layout of the game's TreasureTable.txt files.
	public static readonly string Larian = String.Join("\r\n", new string[]
	{
		"treasure itemtypes \"Common\",\"Uncommon\",\"Rare\",\"Epic\",\"Legendary\",\"Divine\",\"Unique\"",
		"new treasuretable \"TEST_Supplies\"",
		"new subtable \"1,2;2,1\"",
		"object category \"I_Test_Bread\",1,0,0,0,0,0,0,0",
		"object category \"I_Test_Cheese\",2,0,0,0,0,0,0,0",
		"new subtable \"1,1\"",
		"object category \"I_Test_Apple\",1,0,0,0,0,0,0,0",
		"new treasuretable \"TEST_Trader\"",
		"CanMerge 1",
		"new subtable \"1,1\"",
		"object category \"T_Test_Herbs\",1,0,0,0,0,0,0,0",
		"new treasuretable \"TEST_Gold\"",
		"new subtable \"5,1\"",
		"StartLevel \"1\"",
		"EndLevel \"1\"",
		"object category \"Gold\",1,0,0,0,0,0,0,0",
		""
	});

	[Fact]
	public void Read_ParsesTables()
	{
		var records = TreasureTableReader.Read(Larian, "Public/A/Stats/Generated/TreasureTable.txt");

		Assert.Equal(new[] { "TEST_Supplies", "TEST_Trader", "TEST_Gold" }, records.Select(x => x.Key));
		var supplies = records[0];
		Assert.Equal(MergeRecordKind.TreasureTable, supplies.Kind);
		Assert.Empty(supplies.Fields);
		Assert.Equal(2, supplies.Children.Count);
		Assert.Equal("1,2;2,1", supplies.Children[0].Fields[0].Value);
		Assert.Equal(new[] { "I_Test_Bread", "I_Test_Cheese" }, supplies.Children[0].Children.Select(x => x.Key));
		Assert.Equal("2,0,0,0,0,0,0,0", supplies.Children[0].Children[1].Fields.Single(x => x.Name == TreasureTableReader.ValuesField).Value);

		Assert.True(TreasureTableReader.IsCanMerge(records[1]));
		Assert.False(TreasureTableReader.IsCanMerge(supplies));

		var gold = records[2].Children.Single();
		Assert.Equal(new[] { "Value", "StartLevel", "EndLevel" }, gold.Fields.Select(x => x.Name));
		Assert.Equal("1", gold.Fields[1].Value);
	}

	[Fact]
	public void RoundTrip_IsUnchanged()
	{
		var records = TreasureTableReader.Read(Larian, "x");

		Assert.Equal(Larian, TreasureTableWriter.Write(records));
	}

	[Fact]
	public void Read_ToleratesLfCommentsAndBlankLines()
	{
		var text = "// loot\nnew treasuretable \"A\"\n\nnew subtable \"1,1\"\n  object category \"X\",1,0,0,0,0,0,0,0\n";

		var record = Assert.Single(TreasureTableReader.Read(text, "x"));

		Assert.Equal("X", record.Children.Single().Children.Single().Key);
	}
}
