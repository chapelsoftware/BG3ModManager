using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Reads Stats/Generated/TreasureTable.txt:
/// <code>
/// treasure itemtypes "Common","Uncommon",...
/// new treasuretable "Name"
/// CanMerge 1
/// new subtable "1,1;2,1"
/// StartLevel "1"
/// EndLevel "1"
/// object category "I_Item",1,0,0,0,0,0,0,0
/// </code>
/// Each table becomes a TreasureTable record keyed by name. Lines before the first subtable (CanMerge) are fields.
/// Each subtable is a child with Id "Subtable", its spec in the field "Value" plus any StartLevel/EndLevel lines as fields,
/// and its object lines as children with Id "Object", Key = the item or table name, and the fields "Category"
/// (the name) and "Values" (the numbers after it, as written).
/// </summary>
public static class TreasureTableReader
{
	public const string SubtableId = "Subtable";
	public const string ObjectId = "Object";
	public const string SubtableValueField = "Value";
	public const string CategoryField = "Category";
	public const string ValuesField = "Values";
	public const string CanMergeField = "CanMerge";

	public static List<MergeRecord> Read(string text, string sourcePath)
	{
		var records = new List<MergeRecord>();
		if (String.IsNullOrEmpty(text))
		{
			return records;
		}

		MergeRecord table = null;
		MergeChildNode subtable = null;
		using var reader = new StringReader(text);
		string line;
		while ((line = reader.ReadLine()) != null)
		{
			line = line.Trim().TrimStart('﻿');
			if (line.Length == 0 || line.StartsWith("//"))
			{
				continue;
			}

			if (line.StartsWith("new treasuretable ", StringComparison.OrdinalIgnoreCase))
			{
				subtable = null;
				var name = Unquote(line.Substring(18));
				table = String.IsNullOrEmpty(name) ? null : new MergeRecord
				{
					Kind = MergeRecordKind.TreasureTable,
					Key = name,
					SourcePath = sourcePath ?? ""
				};
				if (table != null)
				{
					records.Add(table);
				}
				continue;
			}

			if (table == null)
			{
				// e.g. the treasure itemtypes header
				continue;
			}

			if (line.StartsWith("new subtable ", StringComparison.OrdinalIgnoreCase))
			{
				subtable = new MergeChildNode { Id = SubtableId };
				subtable.Fields.Add(new MergeField { Name = SubtableValueField, Value = Unquote(line.Substring(13)) });
				table.Children.Add(subtable);
			}
			else if (line.StartsWith("object category ", StringComparison.OrdinalIgnoreCase))
			{
				if (subtable == null)
				{
					continue;
				}
				var rest = line.Substring(16).Trim();
				var category = rest;
				var values = "";
				if (rest.StartsWith('"'))
				{
					var end = rest.IndexOf('"', 1);
					if (end > 0)
					{
						category = rest.Substring(1, end - 1);
						values = rest.Substring(end + 1).TrimStart(',', ' ');
					}
				}
				var item = new MergeChildNode { Id = ObjectId, Key = category };
				item.Fields.Add(new MergeField { Name = CategoryField, Value = category });
				item.Fields.Add(new MergeField { Name = ValuesField, Value = values });
				subtable.Children.Add(item);
			}
			else
			{
				// Keyword value lines: CanMerge 1 on the table, StartLevel "1" / EndLevel "1" on a subtable.
				var space = line.IndexOfAny(new char[] { ' ', '\t' });
				if (space <= 0)
				{
					continue;
				}
				var field = new MergeField { Name = line.Substring(0, space), Value = Unquote(line.Substring(space + 1)) };
				var fields = subtable != null ? subtable.Fields : table.Fields;
				var existing = fields.FirstOrDefault(x => x.Name == field.Name);
				if (existing != null)
				{
					existing.Value = field.Value;
				}
				else
				{
					fields.Add(field);
				}
			}
		}
		return records;
	}

	/// <summary>
	/// True if the table's definition appends to an earlier table of the same name instead of replacing it.
	/// </summary>
	public static bool IsCanMerge(MergeRecord record) => record.Kind == MergeRecordKind.TreasureTable && record.GetValue(CanMergeField)?.Trim() == "1";

	private static string Unquote(string text)
	{
		text = text.Trim();
		if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
		{
			return text.Substring(1, text.Length - 2);
		}
		return text;
	}
}
