using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Reads Stats/Generated/ItemCombos.txt:
/// <code>
/// new ItemCombination "Name"
/// data "Type 1" "Object"
///
/// new ItemCombinationResult "Name_1"
/// data "Result 1" "OBJ_..."
/// </code>
/// Both block types become ItemCombo records keyed by name, with Type set to the block type.
/// </summary>
public static class ItemCombosTxtReader
{
	public const string CombinationType = "ItemCombination";
	public const string ResultType = "ItemCombinationResult";

	private static readonly string[] BlockTypes = new string[] { CombinationType, ResultType };

	public static List<MergeRecord> Read(string text, string sourcePath)
	{
		return StatsTxtReader.ReadBlocks(text, sourcePath, MergeRecordKind.ItemCombo, BlockTypes);
	}
}
