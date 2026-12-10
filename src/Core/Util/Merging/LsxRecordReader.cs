using DivinityModManager.Models.Merging;

using System.Xml;
using System.Xml.Linq;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Reads the records of the supported tables (see LsxTableRules) from an LSX document:
/// <code>
/// &lt;save&gt;&lt;version/&gt;&lt;region id="SpellLists"&gt;&lt;node id="root"&gt;&lt;children&gt;&lt;node id="SpellList"&gt;...
/// </code>
/// Attributes become fields (Name = id, Value = value, ValueType = type) and child nodes become MergeChildNodes,
/// recursively. TranslatedString attributes are stored as "handle;version", the same form stats files use.
/// Records without a key, and regions of other tables, are skipped.
/// <para>
/// The document is streamed one record at a time, so large files (RootTemplates) don't have to fit in memory as a tree.
/// RootTemplates records are the GameObjects nodes, keyed by MapKey; their Type is the node id ("GameObjects"),
/// and the template's own type ("character", "item"...) stays in the Type field.
/// </para>
/// </summary>
public static class LsxRecordReader
{
	/// <summary>
	/// Reads the records of every supported region in the document. Returns an empty list if the XML can't be parsed.
	/// </summary>
	/// <param name="idFilter">If set, only records whose Id it accepts are returned. Others are skipped without being built.</param>
	public static List<MergeRecord> Read(string xml, string sourcePath, Predicate<string> idFilter = null)
	{
		var records = new List<MergeRecord>();
		if (String.IsNullOrEmpty(xml))
		{
			return records;
		}

		var settings = new XmlReaderSettings
		{
			IgnoreComments = true,
			IgnoreWhitespace = true,
			IgnoreProcessingInstructions = true,
			DtdProcessing = DtdProcessing.Prohibit
		};

		try
		{
			using var stringReader = new StringReader(xml);
			using var reader = XmlReader.Create(stringReader, settings);

			LsxTableRules.Table table = null;
			var regionId = "";
			reader.MoveToContent();
			while (!reader.EOF)
			{
				if (reader.NodeType == XmlNodeType.Element)
				{
					// save (0) > region (1) > root node (2) > children (3) > record nodes (4)
					if (reader.Depth == 1 && reader.LocalName == "region")
					{
						regionId = reader.GetAttribute("id") ?? "";
						table = LsxTableRules.GetTableByRegion(regionId);
						if (table == null)
						{
							reader.Skip();
							continue;
						}
					}
					else if (reader.Depth == 4 && reader.LocalName == "node" && table != null)
					{
						var element = (XElement)XNode.ReadFrom(reader);
						var record = ReadRecord(element, table, regionId, sourcePath, idFilter);
						if (record != null)
						{
							records.Add(record);
						}
						continue;
					}
				}
				reader.Read();
			}
		}
		catch (XmlException)
		{
			return new List<MergeRecord>();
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
			using var stringReader = new StringReader(xml);
			using var reader = XmlReader.Create(stringReader);
			while (reader.Read())
			{
				if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "version")
				{
					return $"{reader.GetAttribute("major")}.{reader.GetAttribute("minor")}.{reader.GetAttribute("revision")}.{reader.GetAttribute("build")}";
				}
				if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "region")
				{
					break;
				}
			}
		}
		catch (XmlException)
		{
		}
		return null;
	}

	private static MergeRecord ReadRecord(XElement node, LsxTableRules.Table table, string regionId, string sourcePath, Predicate<string> idFilter)
	{
		if ((string)node.Attribute("id") != table.NodeId)
		{
			return null;
		}

		var keyAttribute = node.Elements("attribute").FirstOrDefault(x => (string)x.Attribute("id") == table.KeyAttribute);
		var key = LsxTableRules.NormalizeKey((string)keyAttribute?.Attribute("value"));
		if (String.IsNullOrEmpty(key) || (idFilter != null && !idFilter($"{table.Kind}:{key}")))
		{
			return null;
		}

		var record = new MergeRecord
		{
			Kind = table.Kind,
			Key = key,
			Type = table.NodeId,
			Region = regionId,
			SourcePath = sourcePath ?? ""
		};
		record.Fields.AddRange(node.Elements("attribute").Select(ReadAttribute));
		record.Children.AddRange(GetChildNodes(node).Select(ReadChild));
		return record;
	}

	private static IEnumerable<XElement> GetChildNodes(XElement node)
	{
		return node.Elements("children").SelectMany(x => x.Elements("node"));
	}

	private static MergeChildNode ReadChild(XElement node)
	{
		var child = new MergeChildNode
		{
			Id = (string)node.Attribute("id") ?? "",
			KeyAttribute = (string)node.Attribute("key") ?? ""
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
