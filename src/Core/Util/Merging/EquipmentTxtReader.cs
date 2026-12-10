using DivinityModManager.Models.Merging;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Reads Stats/Generated/Equipment.txt:
/// <code>
/// new equipment "EQP_Name"
/// add initialweaponset "Melee"
/// add equipmentgroup
/// add equipment entry "WPN_Greataxe"
/// </code>
/// Each set becomes an Equipment record keyed by name, with the field "InitialWeaponSet" when set.
/// Each group is a child with Id "EquipmentGroup" (no key: the same group can appear twice), whose entries are
/// children with Id "Entry", Key = the stats name, and the field "Name".
/// </summary>
public static class EquipmentTxtReader
{
	public const string InitialWeaponSetField = "InitialWeaponSet";
	public const string GroupId = "EquipmentGroup";
	public const string EntryId = "Entry";
	public const string EntryNameField = "Name";

	public static List<MergeRecord> Read(string text, string sourcePath)
	{
		var records = new List<MergeRecord>();
		if (String.IsNullOrEmpty(text))
		{
			return records;
		}

		MergeRecord current = null;
		MergeChildNode group = null;
		using var reader = new StringReader(text);
		string line;
		while ((line = reader.ReadLine()) != null)
		{
			line = line.Trim().TrimStart('﻿');
			if (line.Length == 0 || line.StartsWith("//"))
			{
				continue;
			}

			if (line.StartsWith("new equipment ", StringComparison.OrdinalIgnoreCase))
			{
				group = null;
				var name = Unquote(line.Substring(14));
				current = String.IsNullOrEmpty(name) ? null : new MergeRecord
				{
					Kind = MergeRecordKind.Equipment,
					Key = name,
					SourcePath = sourcePath ?? ""
				};
				if (current != null)
				{
					records.Add(current);
				}
			}
			else if (current == null)
			{
				continue;
			}
			else if (line.StartsWith("add initialweaponset ", StringComparison.OrdinalIgnoreCase))
			{
				var value = Unquote(line.Substring(21));
				var field = current.GetField(InitialWeaponSetField);
				if (field != null)
				{
					field.Value = value;
				}
				else
				{
					current.Fields.Add(new MergeField { Name = InitialWeaponSetField, Value = value });
				}
			}
			else if (line.Equals("add equipmentgroup", StringComparison.OrdinalIgnoreCase))
			{
				group = new MergeChildNode { Id = GroupId };
				current.Children.Add(group);
			}
			else if (line.StartsWith("add equipment entry ", StringComparison.OrdinalIgnoreCase))
			{
				if (group == null)
				{
					group = new MergeChildNode { Id = GroupId };
					current.Children.Add(group);
				}
				var name = Unquote(line.Substring(20));
				var entry = new MergeChildNode { Id = EntryId, Key = name };
				entry.Fields.Add(new MergeField { Name = EntryNameField, Value = name });
				group.Children.Add(entry);
			}
		}
		return records;
	}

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
