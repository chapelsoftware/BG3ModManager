namespace DivinityModManager.Models.Merging;

/// <summary>
/// One mod in the load order a merge patch was built from.
/// </summary>
public class MergePatchManifestMod
{
	public string UUID { get; set; }
	public string Name { get; set; }
	public string Folder { get; set; }

	/// <summary>
	/// The mod's Version64.
	/// </summary>
	public ulong Version { get; set; }

	/// <summary>
	/// The pak's file name, without the folder.
	/// </summary>
	public string PakFileName { get; set; }
	public long PakSize { get; set; }

	/// <summary>
	/// The xxHash64 of the pak, or empty if it wasn't computed.
	/// </summary>
	public string PakHash { get; set; }

	/// <summary>
	/// True if the patch has records from this mod, which makes it one of the patch's dependencies.
	/// </summary>
	public bool Contributes { get; set; }

	public override string ToString() => $"[MergePatchManifestMod] Name({Name}) UUID({UUID}) Version({Version}) Contributes({Contributes})";

	public MergePatchManifestMod()
	{
		UUID = "";
		Name = "";
		Folder = "";
		PakFileName = "";
		PakHash = "";
	}
}

/// <summary>
/// Describes a generated merge patch: what it was built from and when. Stored in the pak as Mods/&lt;Folder&gt;/BG3MM_MergePatch.json,
/// which is also how BG3ModManager recognises the patch, and written next to an exported patch for other players.
/// </summary>
public class MergePatchManifest
{
	public const string FileName = "BG3MM_MergePatch.json";
	public const int CurrentManifestVersion = 1;

	public int ManifestVersion { get; set; }

	/// <summary>
	/// The BG3ModManager version that built the patch.
	/// </summary>
	public string GeneratorVersion { get; set; }

	public string PatchUUID { get; set; }
	public string PatchFolder { get; set; }

	/// <summary>
	/// The patch's Version64, bumped whenever its content changes.
	/// </summary>
	public ulong PatchVersion { get; set; }

	public DateTimeOffset BuiltAt { get; set; }

	/// <summary>
	/// MergePatchFingerprint.GetInputFingerprint when the patch was built. The patch is out of date when this no longer matches.
	/// </summary>
	public string InputFingerprint { get; set; }

	/// <summary>
	/// MergePatchFingerprint.GetContentHash of the patch's data files, used to decide whether a rebuild changed anything.
	/// </summary>
	public string ContentHash { get; set; }

	public string BaseGameFingerprint { get; set; }
	public string RulesVersion { get; set; }
	public string DecisionsFingerprint { get; set; }

	/// <summary>
	/// The number of merged records, and how many of them used "the later mod wins" for unresolved fields.
	/// </summary>
	public int RecordCount { get; set; }
	public int DefaultedCount { get; set; }

	/// <summary>
	/// The mods in the load order the patch was built from (without the patch), in load order.
	/// </summary>
	public List<MergePatchManifestMod> Mods { get; set; }

	public IEnumerable<MergePatchManifestMod> ContributingMods => Mods.Where(x => x.Contributes);

	public override string ToString() => $"[MergePatchManifest] PatchUUID({PatchUUID}) PatchVersion({PatchVersion}) Mods({Mods.Count}) InputFingerprint({InputFingerprint})";

	public MergePatchManifest()
	{
		ManifestVersion = CurrentManifestVersion;
		GeneratorVersion = "";
		PatchUUID = "";
		PatchFolder = "";
		InputFingerprint = "";
		ContentHash = "";
		BaseGameFingerprint = "";
		RulesVersion = "";
		DecisionsFingerprint = "";
		Mods = new List<MergePatchManifestMod>();
	}
}
