using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Writes Equipment records in the Equipment.txt format, laid out like Larian's files: CRLF line endings and a blank
/// line after each set.
/// </summary>
public static class EquipmentTxtWriter
{
	public const string NewLine = "\r\n";

	public static string Write(IEnumerable<MergeRecord> records)
	{
		var sb = new StringBuilder();
		foreach (var record in records)
		{
			sb.Append("new equipment \"").Append(record.Key).Append('"').Append(NewLine);
			var weaponSet = record.GetValue(EquipmentTxtReader.InitialWeaponSetField);
			if (weaponSet != null)
			{
				sb.Append("add initialweaponset \"").Append(weaponSet).Append('"').Append(NewLine);
			}
			foreach (var group in record.Children.Where(x => x.Id == EquipmentTxtReader.GroupId))
			{
				sb.Append("add equipmentgroup").Append(NewLine);
				foreach (var entry in group.Children)
				{
					var name = entry.Fields.FirstOrDefault(x => x.Name == EquipmentTxtReader.EntryNameField)?.Value ?? entry.Key;
					sb.Append("add equipment entry \"").Append(name).Append('"').Append(NewLine);
				}
			}
			sb.Append(NewLine);
		}
		return sb.ToString();
	}
}
