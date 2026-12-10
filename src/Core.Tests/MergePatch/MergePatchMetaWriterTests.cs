using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using System.Xml.Linq;

using Xunit;

namespace DivinityModManager.Tests.MergePatch;

public class MergePatchMetaWriterTests
{
	private static string GetAttribute(XElement node, string id)
	{
		return node.Elements("attribute").FirstOrDefault(x => x.Attribute("id")?.Value == id)?.Attribute("value")?.Value;
	}

	[Fact]
	public void Identity_FolderFromUUID()
	{
		var identity = MergePatchIdentity.Create("1234abcd-0000-1111-2222-333344445555");
		Assert.Equal("BG3MM_MergedPatch_1234abcd", identity.Folder);
		Assert.Equal("Mods/BG3MM_MergedPatch_1234abcd/BG3MM_MergePatch.json", identity.ManifestPath);
		Assert.Equal("BG3MM Merged Patch", identity.Name);
	}

	[Fact]
	public void MetaLsx_HasIdentityAndDependencies()
	{
		var identity = MergePatchIdentity.Create("1234abcd-0000-1111-2222-333344445555");
		var deps = new[]
		{
			new MergePatchManifestMod { UUID = "aaaa", Name = "Mod <A> & Co", Folder = "ModA", Version = 42 },
			new MergePatchManifestMod { UUID = "bbbb", Name = "Mod B", Folder = "ModB", Version = 7 }
		};
		var xml = MergePatchMetaWriter.CreateMetaLsx(identity, MergePatchIdentity.InitialVersion + 3, deps);
		var doc = XDocument.Parse(xml);

		var info = doc.Descendants("node").Single(x => x.Attribute("id")?.Value == "ModuleInfo");
		Assert.Equal(identity.UUID, GetAttribute(info, "UUID"));
		Assert.Equal(identity.Folder, GetAttribute(info, "Folder"));
		Assert.Equal(identity.Name, GetAttribute(info, "Name"));
		Assert.Equal((MergePatchIdentity.InitialVersion + 3).ToString(), GetAttribute(info, "Version64"));

		var depNodes = doc.Descendants("node").Single(x => x.Attribute("id")?.Value == "Dependencies").Descendants("node").ToList();
		Assert.Equal(2, depNodes.Count);
		Assert.Equal("Mod <A> & Co", GetAttribute(depNodes[0], "Name"));
		Assert.Equal("42", GetAttribute(depNodes[0], "Version64"));
		Assert.Equal("bbbb", GetAttribute(depNodes[1], "UUID"));
	}
}
