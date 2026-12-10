using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class ItemCombosTxtTests
{
	// Hand-written in the layout of the game's ItemCombos.txt files.
	public static readonly string Larian = String.Join("\r\n", new string[]
	{
		"new ItemCombination \"TEST_Combo\"",
		"data \"Type 1\" \"Object\"",
		"data \"Object 1\" \"OBJ_Test_A\"",
		"data \"Transform 1\" \"Consume\"",
		"data \"Type 2\" \"Object\"",
		"data \"Object 2\" \"OBJ_Test_B\"",
		"data \"Transform 2\" \"Consume\"",
		"",
		"new ItemCombinationResult \"TEST_Combo_1\"",
		"data \"ResultAmount 1\" \"1\"",
		"data \"Result 1\" \"OBJ_Test_C\"",
		"",
		""
	});

	[Fact]
	public void Read_ParsesCombinationsAndResults()
	{
		var records = ItemCombosTxtReader.Read(Larian, "Public/A/Stats/Generated/ItemCombos.txt");

		Assert.Equal(2, records.Count);
		Assert.All(records, x => Assert.Equal(MergeRecordKind.ItemCombo, x.Kind));
		Assert.Equal("ItemCombination", records[0].Type);
		Assert.Equal("ItemCombinationResult", records[1].Type);
		Assert.Equal("OBJ_Test_B", records[0].GetValue("Object 2"));
		Assert.Equal("TEST_Combo_1", records[1].Key);
	}

	[Fact]
	public void RoundTrip_IsUnchanged()
	{
		Assert.Equal(Larian, ItemCombosTxtWriter.Write(ItemCombosTxtReader.Read(Larian, "x")));
	}

	[Fact]
	public void StatsReaderIgnoresItemCombos()
	{
		Assert.Empty(StatsTxtReader.Read(Larian, "x"));
	}
}
