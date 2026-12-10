using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Reads the stats entries of a Stats/Generated/Data .txt file:
/// <code>
/// new entry "Name"
/// type "SpellData"
/// using "Parent"
/// data "Field" "Value"
/// </code>
/// Other blocks in these files (key "X","Y" lines, new itemcolor, new namegroup, add ... lines) are skipped,
/// as are comments, blank lines and anything else that isn't understood.
/// </summary>
public static class StatsTxtReader
{
	private static readonly string[] EntryBlocks = new string[] { "entry" };

	public static List<MergeRecord> Read(string text, string sourcePath)
	{
		return ReadBlocks(text, sourcePath, MergeRecordKind.StatsEntry, EntryBlocks);
	}

	/// <summary>
	/// Reads blocks of the form new &lt;blockType&gt; "Name" followed by type/using/data lines.
	/// For "entry" blocks, Type comes from the type line; for other block types (e.g. ItemCombination), Type is the block type.
	/// Blocks of types not listed are skipped.
	/// </summary>
	public static List<MergeRecord> ReadBlocks(string text, string sourcePath, MergeRecordKind kind, ICollection<string> blockTypes)
	{
		var records = new List<MergeRecord>();
		if (String.IsNullOrEmpty(text))
		{
			return records;
		}

		MergeRecord current = null;
		using var reader = new StringReader(text);
		string line;
		while ((line = reader.ReadLine()) != null)
		{
			line = line.Trim().TrimStart('﻿');
			if (line.Length == 0 || line.StartsWith("//"))
			{
				continue;
			}

			var keyword = GetKeyword(line);
			if (keyword == "new")
			{
				current = null;
				var rest = line.Substring(3).TrimStart();
				// Only the listed block types start a record. Other blocks (new treasuretable, new itemcolor...) are skipped.
				var blockType = GetKeyword(rest);
				if (blockTypes.Contains(blockType))
				{
					var values = ReadQuotedValues(rest.Substring(blockType.Length));
					if (values.Count > 0 && !String.IsNullOrEmpty(values[0]))
					{
						current = new MergeRecord
						{
							Kind = kind,
							Key = values[0],
							Type = blockType == "entry" ? "" : blockType,
							SourcePath = sourcePath ?? ""
						};
						records.Add(current);
					}
				}
				continue;
			}

			if (current == null)
			{
				continue;
			}

			switch (keyword)
			{
				case "type":
				{
					var values = ReadQuotedValues(line.Substring(4));
					if (values.Count > 0)
					{
						current.Type = values[0];
					}
					break;
				}
				case "using":
				{
					var values = ReadQuotedValues(line.Substring(5));
					if (values.Count > 0)
					{
						current.Using = values[0];
					}
					break;
				}
				case "data":
				{
					if (TryReadData(line.Substring(4), out var name, out var value))
					{
						// The game keeps the last value when a field is listed twice.
						var field = current.GetField(name);
						if (field != null)
						{
							field.Value = value;
						}
						else
						{
							current.Fields.Add(new MergeField { Name = name, Value = value });
						}
					}
					break;
				}
			}
		}
		return records;
	}

	private static string GetKeyword(string line)
	{
		var end = 0;
		while (end < line.Length && !Char.IsWhiteSpace(line[end]) && line[end] != '"')
		{
			end++;
		}
		return line.Substring(0, end);
	}

	/// <summary>
	/// Reads "Name" "Value". The value runs to the last quote on the line, so a value containing quotes still reads whole.
	/// </summary>
	private static bool TryReadData(string text, out string name, out string value)
	{
		name = null;
		value = null;

		var nameStart = text.IndexOf('"');
		if (nameStart < 0)
		{
			return false;
		}
		var nameEnd = text.IndexOf('"', nameStart + 1);
		if (nameEnd < 0)
		{
			return false;
		}
		name = text.Substring(nameStart + 1, nameEnd - nameStart - 1);

		var valueStart = text.IndexOf('"', nameEnd + 1);
		var valueEnd = text.LastIndexOf('"');
		if (valueStart < 0 || valueEnd <= valueStart)
		{
			return false;
		}
		value = text.Substring(valueStart + 1, valueEnd - valueStart - 1);
		return !String.IsNullOrEmpty(name);
	}

	private static List<string> ReadQuotedValues(string text)
	{
		var values = new List<string>();
		var i = 0;
		while (i < text.Length)
		{
			var start = text.IndexOf('"', i);
			if (start < 0)
			{
				break;
			}
			var end = text.IndexOf('"', start + 1);
			if (end < 0)
			{
				break;
			}
			values.Add(text.Substring(start + 1, end - start - 1));
			i = end + 1;
		}
		return values;
	}
}
