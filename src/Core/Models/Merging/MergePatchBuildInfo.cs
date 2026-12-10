namespace DivinityModManager.Models.Merging;

/// <summary>
/// What BG3ModManager needs to tell whether its own patch is out of date, stored next to the manifest as
/// Mods/&lt;Folder&gt;/BG3MM_MergePatchBuild.json. Has no timestamps, so the same inputs still give the same pak.
/// </summary>
public class MergePatchBuildInfo
{
	public const string FileName = "BG3MM_MergePatchBuild.json";

	/// <summary>
	/// MergePatchFingerprint.GetInputFingerprint when the patch was built. The patch is out of date when this no longer matches.
	/// </summary>
	public string InputFingerprint { get; set; }

	/// <summary>
	/// MergePatchFingerprint.GetContentHash of the patch's data files and dependencies, to decide whether a rebuild changed anything.
	/// </summary>
	public string ContentHash { get; set; }

	public string BaseGameFingerprint { get; set; }
	public string RulesVersion { get; set; }
	public string DecisionsFingerprint { get; set; }

	/// <summary>
	/// The number of merged records, and how many of them let the later mod win for unresolved fields.
	/// </summary>
	public int RecordCount { get; set; }
	public int DefaultedCount { get; set; }

	/// <summary>
	/// The mods the patch has records from, which are its dependencies.
	/// </summary>
	public List<string> ContributingModUUIDs { get; set; }

	public override string ToString() => $"[MergePatchBuildInfo] InputFingerprint({InputFingerprint}) ContentHash({ContentHash}) RecordCount({RecordCount})";

	public MergePatchBuildInfo()
	{
		InputFingerprint = "";
		ContentHash = "";
		BaseGameFingerprint = "";
		RulesVersion = "";
		DecisionsFingerprint = "";
		ContributingModUUIDs = new List<string>();
	}
}
