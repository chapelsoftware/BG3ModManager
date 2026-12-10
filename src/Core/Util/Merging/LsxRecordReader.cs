using DivinityModManager.Models.Merging;

using System.Xml.Linq;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Reads the records of the supported tables (see LsxTableRules) from an LSX document:
/// <code>
/// &lt;save&gt;&lt;version/&gt;&lt;region id="SpellLists"&gt;&lt;node id="root"&gt;&lt;children&gt;&lt;node id="SpellList"&gt;...
/// </code>
/// Attributes become fields (Name = id, Value = value, ValueType = type) and child nodes become MergeChildNodes.
/// TranslatedString attributes are stored as "handle;version", the same form stats files use.
/// Records without a UUID, and regions of other tables, are skipped.
/// </summary>
public static class LsxRecordReader
{
	/// <summary>
	/// Reads the records of every supported region in the document. Returns an empty list if the XML can't be parsed.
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
			doc = XDocument.Parse(xml);
		}
		catch (System.Xml.XmlException)
		{
			return records;
		}

		var save = doc.Root;
		if (save == null)
		{
			return records;
		}

		foreach (var region in save.Elements("region"))
		{
			var regionId = (string)region.Attribute("id") ?? "";
			var table = LsxTableRules.GetTableByRegion(regionId);
			if (table == null)
			{
				continue;
			}

			foreach (var root in region.Elements("node"))
			{
				foreach (var node in GetChildNodes(root))
				{
					if ((string)node.Attribute("id") != table.NodeId)
					{
						continue;
					}

					var record = new MergeRecord
					{
						Kind = table.Kind,
						Type = table.NodeId,
						Region = regionId,
						SourcePath = sourcePath ?? ""
					};
					record.Fields.AddRange(node.Elements("attribute").Select(ReadAttribute));
					record.Children.AddRange(GetChildNodes(node).Select(ReadChild));
					record.Key = LsxTableRules.NormalizeKey(record.GetValue(LsxTableRules.KeyAttribute));
					if (!String.IsNullOrEmpty(record.Key))
					{
						records.Add(record);
					}
				}
			}
		}
		return records;
	}

	/// <summary>
	/// The version element's values as "major.minor.revision.build", or null if there isn't one.
	/// </summary>
	public static string ReadVersion(string xml)
	{
		try
		{
			var version = XDocument.Parse(xml).Root?.Element("version");
			if (version == null)
			{
				return null;
			}
			return $"{(string)version.Attribute("major")}.{(string)version.Attribute("minor")}.{(string)version.Attribute("revision")}.{(string)version.Attribute("build")}";
		}
		catch (System.Xml.XmlException)
		{
			return null;
		}
	}

	private static IEnumerable<XElement> GetChildNodes(XElement node)
	{
		return node.Elements("children").SelectMany(x => x.Elements("node"));
	}

	private static MergeChildNode ReadChild(XElement node)
	{
		var child = new MergeChildNode
		{
			Id = (string)node.Attribute("id") ?? ""
		};
		child.Fields.AddRange(node.Elements("attribute").Select(ReadAttribute));
		child.Children.AddRange(GetChildNodes(node).Select(ReadChild));
		child.Key = LsxTableRules.GetChildKey(child);
		return child;
	}

	private static MergeField ReadAttribute(XElement attribute)
	{
		var field = new MergeField
		{
			Name = (string)attribute.Attribute("id") ?? "",
			ValueType = (string)attribute.Attribute("type") ?? ""
		};

		var handle = (string)attribute.Attribute("handle");
		var value = (string)attribute.Attribute("value");
		if (handle != null)
		{
			// TranslatedString / TranslatedFSString: handle plus an optional version. Any inline text is dropped.
			var version = (string)attribute.Attribute("version");
			field.Value = version != null ? $"{handle};{version}" : handle;
		}
		else if (value != null)
		{
			field.Value = value;
		}
		else if (attribute.HasElements)
		{
			// Vectors in Larian's files are child elements, e.g. <float4 x="1" y="2" z="3" w="4"/>. Kept as raw XML.
			field.Value = String.Concat(attribute.Elements().Select(x => x.ToString(SaveOptions.DisableFormatting)));
		}
		return field;
	}
}
