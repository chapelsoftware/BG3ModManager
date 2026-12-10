using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Writes ItemCombo records in the ItemCombos.txt format: new &lt;Type&gt; "Name", data lines, then a blank line.
/// </summary>
public static class ItemCombosTxtWriter
{
	public static string Write(IEnumerable<MergeRecord> records)
	{
		return StatsTxtWriter.WriteBlocks(records);
	}
}
