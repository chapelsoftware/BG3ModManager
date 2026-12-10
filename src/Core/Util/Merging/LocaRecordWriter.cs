using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Writes LocaHandle records as loca XML, laid out like LSLib's: tab indents, one content element per handle.
/// IMergePatchWriter converts the result to a binary .loca when the path ends in ".loca.xml".
/// </summary>
public static class LocaRecordWriter
{
	public const string NewLine = "\r\n";

	/// <summary>
	/// Writes the records in the given order. A missing Version is written as 1.
	/// </summary>
	public static string Write(IEnumerable<MergeRecord> records)
	{
		var sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>").Append(NewLine);
		sb.Append("<contentList>").Append(NewLine);
		foreach (var record in records)
		{
			var version = record.GetValue(LocaRecordReader.VersionField);
			if (String.IsNullOrEmpty(version))
			{
				version = "1";
			}
			sb.Append("\t<content contentuid=\"").Append(LsxRecordWriter.Escape(record.Key))
				.Append("\" version=\"").Append(LsxRecordWriter.Escape(version)).Append("\">")
				.Append(EscapeText(record.GetValue(LocaRecordReader.TextField)))
				.Append("</content>").Append(NewLine);
		}
		sb.Append("</contentList>").Append(NewLine);
		return sb.ToString();
	}

	private static string EscapeText(string text)
	{
		if (String.IsNullOrEmpty(text))
		{
			return "";
		}
		// \r is escaped too, since XML readers turn a raw CRLF into LF.
		return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\r", "&#xD;");
	}
}
