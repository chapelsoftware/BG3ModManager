using DivinityModManager.Models.Merging;

using System.Xml.Linq;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Reads loca XML (what LSLib converts .loca files to):
/// <code>
/// &lt;contentList&gt;&lt;content contentuid="h..." version="1"&gt;Text&lt;/content&gt;&lt;/contentList&gt;
/// </code>
/// Each content element becomes a LocaHandle record keyed by contentuid, with the fields Text and Version.
/// </summary>
public static class LocaRecordReader
{
	public const string TextField = "Text";
	public const string VersionField = "Version";

	/// <summary>
	/// Returns an empty list if the XML can't be parsed.
	/// </summary>
	public static List<MergeRecord> Read(string xml, string sourcePath)
	{
		var records = new List<MergeRecord>();
		if (String.IsNullOrEmpty(xml))
		{
			return records;
		}

		XDocument doc;
		try
		{
			doc = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
		}
		catch (System.Xml.XmlException)
		{
			return records;
		}

		if (doc.Root == null)
		{
			return records;
		}

		foreach (var content in doc.Root.Elements("content"))
		{
			var handle = (string)content.Attribute("contentuid");
			if (String.IsNullOrEmpty(handle))
			{
				continue;
			}
			var record = new MergeRecord
			{
				Kind = MergeRecordKind.LocaHandle,
				Key = handle,
				SourcePath = sourcePath ?? ""
			};
			record.Fields.Add(new MergeField { Name = TextField, Value = content.Value });
			record.Fields.Add(new MergeField { Name = VersionField, Value = (string)content.Attribute("version") ?? "1" });
			records.Add(record);
		}
		return records;
	}
}
