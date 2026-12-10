using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Writes TreasureTable records in the TreasureTable.txt format, laid out like Larian's files:
/// the treasure itemtypes header, then each table with no blank lines, CRLF line endings.
/// Table and subtable fields are written as Name value lines; CanMerge unquoted, others quoted, as in the game's files.
/// </summary>
public static class TreasureTableWriter
{
	public const string NewLine = "\r\n";
	public const string Header = "treasure itemtypes \"Common\",\"Uncommon\",\"Rare\",\"Epic\",\"Legendary\",\"Divine\",\"Unique\"";

	/// <summary>
	/// Fields written without quotes.
	/// </summary>
	public static readonly string[] UnquotedFields = new string[] { TreasureTableReader.CanMergeField };

	public static string Write(IEnumerable<MergeRecord> records, bool writeHeader = true)
	{
		var sb = new StringBuilder();
		if (writeHeader)
		{
			sb.Append(Header).Append(NewLine);
		}
		foreach (var record in records)
		{
			sb.Append("new treasuretable \"").Append(record.Key).Append('"').Append(NewLine);
			foreach (var field in record.Fields)
			{
				WriteField(sb, field);
			}
			foreach (var subtable in record.Children.Where(x => x.Id == TreasureTableReader.SubtableId))
			{
				var value = subtable.Fields.FirstOrDefault(x => x.Name == TreasureTableReader.SubtableValueField)?.Value ?? "";
				sb.Append("new subtable \"").Append(value).Append('"').Append(NewLine);
				foreach (var field in subtable.Fields.Where(x => x.Name != TreasureTableReader.SubtableValueField))
				{
					WriteField(sb, field);
				}
				foreach (var item in subtable.Children)
				{
					var category = item.Fields.FirstOrDefault(x => x.Name == TreasureTableReader.CategoryField)?.Value ?? item.Key;
					var values = item.Fields.FirstOrDefault(x => x.Name == TreasureTableReader.ValuesField)?.Value ?? "";
					sb.Append("object category \"").Append(category).Append('"');
					if (!String.IsNullOrEmpty(values))
					{
						sb.Append(',').Append(values);
					}
					sb.Append(NewLine);
				}
			}
		}
		return sb.ToString();
	}

	private static void WriteField(StringBuilder sb, MergeField field)
	{
		sb.Append(field.Name).Append(' ');
		if (UnquotedFields.Contains(field.Name))
		{
			sb.Append(field.Value ?? "");
		}
		else
		{
			sb.Append('"').Append(field.Value ?? "").Append('"');
		}
		sb.Append(NewLine);
	}
}
