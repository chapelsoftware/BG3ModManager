using DivinityModManager.Models.Merging;

using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Writes LSX documents the way Larian's own files are laid out: an XML declaration, a version element,
/// one region, 4-space indents and CRLF line endings. Attributes are sorted by id (as in the game's files),
/// so the output depends only on the content.
/// </summary>
public static class LsxRecordWriter
{
	public const string NewLine = "\r\n";

	/// <summary>
	/// The version GustavX's Progressions.lsx ships with.
	/// </summary>
	public const string DefaultVersion = "4.8.0.10";

	/// <summary>
	/// Writes the records as one region's root children, in the given order.
	/// </summary>
	/// <param name="version">"major.minor.revision.build", or null for DefaultVersion.</param>
	public static string Write(string region, IEnumerable<MergeRecord> records, string version = null)
	{
		var table = LsxTableRules.GetTableByRegion(region);
		return WriteDocument(region, ToNodes(records), version, table?.RootNodeId ?? "root", table?.LslibMeta);
	}

	/// <summary>
	/// Writes the records as a table's document, with the table's root node id, version and LSLib metadata.
	/// </summary>
	public static string Write(LsxTableRules.Table table, IEnumerable<MergeRecord> records)
	{
		return WriteDocument(table.Region, ToNodes(records), table.Version, table.RootNodeId, table.LslibMeta);
	}

	private static IEnumerable<MergeChildNode> ToNodes(IEnumerable<MergeRecord> records)
	{
		return records.Select(x => new MergeChildNode
		{
			Id = x.Type,
			Key = x.Key,
			Fields = x.Fields,
			Children = x.Children
		});
	}

	/// <summary>
	/// Writes a document with one region whose root node has the given children.
	/// </summary>
	/// <param name="lslibMeta">LSLib's lslib_meta value for the version element, or null to leave it out.</param>
	public static string WriteDocument(string region, IEnumerable<MergeChildNode> rootChildren, string version = null, string rootNodeId = "root", string lslibMeta = null)
	{
		var parts = (version ?? DefaultVersion).Split('.');
		string Part(int i) => i < parts.Length ? parts[i] : "0";

		var sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>").Append(NewLine);
		sb.Append("<save>").Append(NewLine);
		sb.Append("    <version major=\"").Append(Escape(Part(0))).Append("\" minor=\"").Append(Escape(Part(1)))
			.Append("\" revision=\"").Append(Escape(Part(2))).Append("\" build=\"").Append(Escape(Part(3))).Append('"');
		if (!String.IsNullOrEmpty(lslibMeta))
		{
			sb.Append(" lslib_meta=\"").Append(Escape(lslibMeta)).Append('"');
		}
		sb.Append("/>").Append(NewLine);
		sb.Append("    <region id=\"").Append(Escape(region)).Append("\">").Append(NewLine);
		WriteNode(sb, new MergeChildNode { Id = rootNodeId, Children = rootChildren.ToList() }, 2);
		sb.Append("    </region>").Append(NewLine);
		sb.Append("</save>").Append(NewLine);
		return sb.ToString();
	}

	public static void WriteNode(StringBuilder sb, MergeChildNode node, int depth)
	{
		var indent = new string(' ', depth * 4);
		sb.Append(indent).Append("<node id=\"").Append(Escape(node.Id)).Append('"');
		if (!String.IsNullOrEmpty(node.KeyAttribute))
		{
			sb.Append(" key=\"").Append(Escape(node.KeyAttribute)).Append('"');
		}
		if (node.Fields.Count == 0 && node.Children.Count == 0)
		{
			sb.Append("/>").Append(NewLine);
			return;
		}
		sb.Append('>').Append(NewLine);

		foreach (var field in node.Fields.OrderBy(x => x.Name, StringComparer.Ordinal))
		{
			WriteAttribute(sb, field, depth + 1);
		}

		if (node.Children.Count > 0)
		{
			sb.Append(indent).Append("    <children>").Append(NewLine);
			foreach (var child in node.Children)
			{
				WriteNode(sb, child, depth + 2);
			}
			sb.Append(indent).Append("    </children>").Append(NewLine);
		}

		sb.Append(indent).Append("</node>").Append(NewLine);
	}

	private static void WriteAttribute(StringBuilder sb, MergeField field, int depth)
	{
		var indent = new string(' ', depth * 4);
		var value = field.Value ?? "";
		sb.Append(indent).Append("<attribute id=\"").Append(Escape(field.Name)).Append("\" type=\"").Append(Escape(field.ValueType)).Append('"');

		if (IsTranslatedString(field.ValueType))
		{
			var separator = value.LastIndexOf(';');
			if (separator >= 0)
			{
				sb.Append(" handle=\"").Append(Escape(value.Substring(0, separator)))
					.Append("\" version=\"").Append(Escape(value.Substring(separator + 1))).Append("\"/>");
			}
			else
			{
				sb.Append(" handle=\"").Append(Escape(value)).Append("\"/>");
			}
		}
		else if (IsRawVector(field.ValueType, value))
		{
			sb.Append('>').Append(NewLine);
			sb.Append(indent).Append("    ").Append(value).Append(NewLine);
			sb.Append(indent).Append("</attribute>");
		}
		else
		{
			sb.Append(" value=\"").Append(Escape(value)).Append("\"/>");
		}
		sb.Append(NewLine);
	}

	private static bool IsTranslatedString(string type) => type == "TranslatedString" || type == "TranslatedFSString";

	private static bool IsRawVector(string type, string value)
	{
		return value.StartsWith('<') && (type.StartsWith("fvec") || type.StartsWith("ivec") || type.StartsWith("mat"));
	}

	/// <summary>
	/// Escapes text for an XML attribute value. Line breaks and tabs are escaped so they survive reading back.
	/// </summary>
	public static string Escape(string value)
	{
		if (String.IsNullOrEmpty(value))
		{
			return "";
		}
		var sb = new StringBuilder(value.Length);
		foreach (var c in value)
		{
			switch (c)
			{
				case '&':
					sb.Append("&amp;");
					break;
				case '<':
					sb.Append("&lt;");
					break;
				case '>':
					sb.Append("&gt;");
					break;
				case '"':
					sb.Append("&quot;");
					break;
				case '\'':
					// Larian's files escape apostrophes too.
					sb.Append("&apos;");
					break;
				case '\r':
					sb.Append("&#xD;");
					break;
				case '\n':
					sb.Append("&#xA;");
					break;
				case '\t':
					sb.Append("&#x9;");
					break;
				default:
					sb.Append(c);
					break;
			}
		}
		return sb.ToString();
	}
}
