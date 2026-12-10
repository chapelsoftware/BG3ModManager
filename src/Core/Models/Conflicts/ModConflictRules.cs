using System.Text.RegularExpressions;

namespace DivinityModManager.Models.Conflicts;

/// <summary>
/// Which conflicts to hide, and how pak paths are compared.
/// </summary>
public class ModConflictRules
{
	/// <summary>
	/// Files that never conflict in a meaningful way.
	/// Two meta.lsx files only collide when two paks use the same folder, which the mod loader already reports as duplicates.
	/// Markdown files (readmes and notes some mods include) are never read by the game.
	/// </summary>
	public static readonly string[] DefaultIgnoredPaths = new string[]
	{
		"Mods/*/meta.lsx",
		"**.md",
	};

	public static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

	private readonly List<Regex> _ignoredPatterns;

	/// <summary>
	/// Glob patterns for paths to hide, compared case-insensitively.
	/// * matches within one folder, ** across folders.
	/// </summary>
	public List<string> IgnoredPaths { get; private set; }

	public bool IsIgnored(string normalizedPath) => _ignoredPatterns.Any(x => x.IsMatch(normalizedPath));

	/// <summary>
	/// Uses forward slashes and removes any leading slash. Compare the result with PathComparer.
	/// </summary>
	public static string NormalizePath(string path)
	{
		if (String.IsNullOrEmpty(path))
		{
			return "";
		}
		return path.Replace('\\', '/').TrimStart('/');
	}

	private static Regex GlobToRegex(string glob)
	{
		var pattern = Regex.Escape(NormalizePath(glob))
			.Replace(@"\*\*", "\u0001")
			.Replace(@"\*", "[^/]*")
			.Replace(@"\?", "[^/]")
			.Replace("\u0001", ".*");
		return new Regex($"^{pattern}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
	}

	public ModConflictRules(IEnumerable<string> ignoredPaths)
	{
		IgnoredPaths = ignoredPaths != null ? ignoredPaths.ToList() : new List<string>();
		_ignoredPatterns = IgnoredPaths.Select(GlobToRegex).ToList();
	}

	public ModConflictRules() : this(DefaultIgnoredPaths) { }
}
