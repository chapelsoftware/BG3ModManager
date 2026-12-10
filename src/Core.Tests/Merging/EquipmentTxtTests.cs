using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

public class EquipmentTxtTests
{
	// Hand-written in the layout of the game's Equipment.txt files.
	public static readonly string Larian = String.Join("\r\n", new string[]
	{
		"new equipment \"EQP_Test_Empty\"",
		"",
		"new equipment \"EQP_Test_Unarmed\"",
		"add initialweaponset \"Melee\"",
		"",
		"new equipment \"EQP_Test_Fighter\"",
		"add initialweaponset \"Melee\"",
		"add equipmentgroup",
		"add equipment entry \"WPN_Test_Sword\"",
		"add equipmentgroup",
		"add equipment entry \"OBJ_Test_Potion\"",
		"add equipmentgroup",
		"add equipment entry \"OBJ_Test_Potion\"",
		"add equipmentgroup",
		"add equipment entry \"ARM_Test_A\"",
		"add equipment entry \"ARM_Test_B\"",
		"",
		""
	});

	[Fact]
	public void Read_ParsesSets()
	{
		var records = EquipmentTxtReader.Read(Larian, "Public/A/Stats/Generated/Equipment.txt");

		Assert.Equal(new[] { "EQP_Test_Empty", "EQP_Test_Unarmed", "EQP_Test_Fighter" }, records.Select(x => x.Key));
		Assert.All(records, x => Assert.Equal(MergeRecordKind.Equipment, x.Kind));
		Assert.Null(records[0].GetValue(EquipmentTxtReader.InitialWeaponSetField));
		Assert.Equal("Melee", records[1].GetValue(EquipmentTxtReader.InitialWeaponSetField));
		var fighter = records[2];
		Assert.Equal(4, fighter.Children.Count);
		Assert.All(fighter.Children, x => Assert.Equal("", x.Key));
		Assert.Equal(new[] { "ARM_Test_A", "ARM_Test_B" }, fighter.Children[3].Children.Select(x => x.Key));
	}

	[Fact]
	public void RoundTrip_IsUnchanged()
	{
		Assert.Equal(Larian, EquipmentTxtWriter.Write(EquipmentTxtReader.Read(Larian, "x")));
	}
}
