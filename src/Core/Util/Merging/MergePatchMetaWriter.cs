using DivinityModManager.Models.Merging;

using System.Security;
using System.Text;

namespace DivinityModManager.Util.Merging;

/// <summary>
/// Writes the merge patch's meta.lsx, which lists the mods it has records from as dependencies,
/// so the game warns if one of them is missing.
/// </summary>
public static class MergePatchMetaWriter
{
	private static string Attribute(string id, string type, string value) => $"<attribute id=\"{id}\" type=\"{type}\" value=\"{SecurityElement.Escape(value ?? "")}\"/>";

	public static string CreateMetaLsx(MergePatchIdentity identity, ulong version, IEnumerable<MergePatchManifestMod> dependencies)
	{
		var sb = new StringBuilder();
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
		sb.Append("<save>\n");
		sb.Append("\t<version major=\"4\" minor=\"7\" revision=\"1\" build=\"3\"/>\n");
		sb.Append("\t<region id=\"Config\">\n");
		sb.Append("\t\t<node id=\"root\">\n");
		sb.Append("\t\t\t<children>\n");
		sb.Append("\t\t\t\t<node id=\"Dependencies\">\n");
		sb.Append("\t\t\t\t\t<children>\n");
		foreach (var mod in dependencies)
		{
			sb.Append("\t\t\t\t\t\t<node id=\"ModuleShortDesc\">\n");
			sb.Append("\t\t\t\t\t\t\t").Append(Attribute("Folder", "LSString", mod.Folder)).Append('\n');
			sb.Append("\t\t\t\t\t\t\t").Append(Attribute("MD5", "LSString", "")).Append('\n');
			sb.Append("\t\t\t\t\t\t\t").Append(Attribute("Name", "LSString", mod.Name)).Append('\n');
			sb.Append("\t\t\t\t\t\t\t").Append(Attribute("PublishHandle", "uint64", "0")).Append('\n');
			sb.Append("\t\t\t\t\t\t\t").Append(Attribute("UUID", "guid", mod.UUID)).Append('\n');
			sb.Append("\t\t\t\t\t\t\t").Append(Attribute("Version64", "int64", mod.Version.ToString())).Append('\n');
			sb.Append("\t\t\t\t\t\t</node>\n");
		}
		sb.Append("\t\t\t\t\t</children>\n");
		sb.Append("\t\t\t\t</node>\n");
		sb.Append("\t\t\t\t<node id=\"ModuleInfo\">\n");
		sb.Append("\t\t\t\t\t").Append(Attribute("Author", "LSString", identity.Author)).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("CharacterCreationLevelName", "FixedString", "")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("Description", "LSString", identity.Description)).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("FileSize", "uint64", "0")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("Folder", "LSString", identity.Folder)).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("LobbyLevelName", "FixedString", "")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("MD5", "LSString", "")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("MainMenuBackgroundVideo", "FixedString", "")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("MenuLevelName", "FixedString", "")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("Name", "LSString", identity.Name)).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("NumPlayers", "uint8", "4")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("PhotoBooth", "FixedString", "")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("PublishHandle", "uint64", "0")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("StartupLevelName", "FixedString", "")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("Tags", "LSString", "")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("Type", "FixedString", "Add-on")).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("UUID", "FixedString", identity.UUID)).Append('\n');
		sb.Append("\t\t\t\t\t").Append(Attribute("Version64", "int64", version.ToString())).Append('\n');
		sb.Append("\t\t\t\t\t<children>\n");
		sb.Append("\t\t\t\t\t\t<node id=\"PublishVersion\">\n");
		sb.Append("\t\t\t\t\t\t\t").Append(Attribute("Version64", "int64", version.ToString())).Append('\n');
		sb.Append("\t\t\t\t\t\t</node>\n");
		sb.Append("\t\t\t\t\t\t<node id=\"Scripts\"/>\n");
		sb.Append("\t\t\t\t\t\t<node id=\"TargetModes\">\n");
		sb.Append("\t\t\t\t\t\t\t<children>\n");
		sb.Append("\t\t\t\t\t\t\t\t<node id=\"Target\">\n");
		sb.Append("\t\t\t\t\t\t\t\t\t").Append(Attribute("Object", "FixedString", "Story")).Append('\n');
		sb.Append("\t\t\t\t\t\t\t\t</node>\n");
		sb.Append("\t\t\t\t\t\t\t</children>\n");
		sb.Append("\t\t\t\t\t\t</node>\n");
		sb.Append("\t\t\t\t\t</children>\n");
		sb.Append("\t\t\t\t</node>\n");
		sb.Append("\t\t\t</children>\n");
		sb.Append("\t\t</node>\n");
		sb.Append("\t</region>\n");
		sb.Append("</save>\n");
		return sb.ToString();
	}
}
