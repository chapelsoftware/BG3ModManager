using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Writes stats entries in the game's .txt format, the way Larian's files are laid out:
/// CRLF line endings and a blank line after each entry. The output depends only on the records and their order.
/// </summary>
public static class StatsTxtWriter
{
	public const string NewLine = "\r\n";

	/// <summary>
	/// Fields Larian's files list before the using line (spell and status subtypes).
	/// </summary>
	public static readonly string[] FieldsBeforeUsing = new string[] { "SpellType", "StatusType" };

	public static string Write(IEnumerable<MergeRecord> records)
	{
		var sb = new StringBuilder();
		foreach (var record in records)
		{
			WriteEntry(sb, record);
		}
		return sb.ToString();
	}

	/// <summary>
	/// Writes blocks whose Type is the block keyword, e.g. new ItemCombination "Name" followed by data lines.
	/// </summary>
	public static string WriteBlocks(IEnumerable<MergeRecord> records)
	{
		var sb = new StringBuilder();
		foreach (var record in records)
		{
			sb.Append("new ").Append(record.Type).Append(" \"").Append(record.Key).Append('"').Append(NewLine);
			foreach (var field in record.Fields)
			{
				WriteField(sb, field);
			}
			sb.Append(NewLine);
		}
		return sb.ToString();
	}

	public static void WriteEntry(StringBuilder sb, MergeRecord record)
	{
		sb.Append("new entry \"").Append(record.Key).Append('"').Append(NewLine);
		if (!String.IsNullOrEmpty(record.Type))
		{
			sb.Append("type \"").Append(record.Type).Append('"').Append(NewLine);
		}
		var fields = record.Fields;
		if (!String.IsNullOrEmpty(record.Using))
		{
			var first = fields.Where(x => FieldsBeforeUsing.Contains(x.Name)).ToList();
			foreach (var field in first)
			{
				WriteField(sb, field);
			}
			sb.Append("using \"").Append(record.Using).Append('"').Append(NewLine);
			fields = fields.Except(first).ToList();
		}
		foreach (var field in fields)
		{
			WriteField(sb, field);
		}
		sb.Append(NewLine);
	}

	private static void WriteField(StringBuilder sb, MergeField field)
	{
		sb.Append("data \"").Append(field.Name).Append("\" \"").Append(field.Value ?? "").Append('"').Append(NewLine);
	}
}
