using DivinityModManager.Models.Merging;

using LSLib.LS;
using LSLib.LS.Enums;

using System.Text;

namespace DivinityModManager.Util.Merging.Pak;

/// <summary>
/// Writes the merge patch pak with LSLib.
/// <para>Format: package version V18 (the BG3 format, and the first entry in LSLib's converter), LZ4 at the maximum level
/// (the flags 0x42 the game's own paks use; non-chunked LZ4 is managed code in LSLib, so no native code is needed),
/// header priority 0 and no flags, like a normal mod pak.</para>
/// <para>Deterministic: entries are sorted by path (ordinal), text is UTF-8 without a byte order mark, V18 headers have no timestamps,
/// and the archive MD5 is left empty (PackageBuildData.Hash = false), so the same files produce the same bytes.</para>
/// <para>The pak is written to "&lt;pakPath&gt;.tmp" in the target folder, read back to check it, then swapped in.
/// The previous pak is kept as "&lt;pakPath&gt;.bak" (one generation). Neither name ends in .pak, so the mod loader ignores them.</para>
/// </summary>
public class LslibMergePatchWriter : IMergePatchWriter
{
	private static readonly StringComparison SCOMP = StringComparison.OrdinalIgnoreCase;
	private static readonly UTF8Encoding _utf8NoBom = new UTF8Encoding(false);

	public const string LocaXmlExtension = ".loca.xml";
	public const string LsfLsxExtension = ".lsf.lsx";
	public const string TempExtension = ".tmp";
	public const string BackupExtension = ".bak";

	public PackageVersion Version { get; set; } = PackageVersion.V18;
	public CompressionMethod Compression { get; set; } = CompressionMethod.LZ4;
	public LSCompressionLevel CompressionLevel { get; set; } = LSCompressionLevel.Max;
	public byte Priority { get; set; } = 0;

	public void Write(string pakPath, IReadOnlyDictionary<string, string> files)
	{
		ArgumentException.ThrowIfNullOrEmpty(pakPath);
		ArgumentNullException.ThrowIfNull(files);

		var build = new PackageBuildData()
		{
			Version = Version,
			Compression = Compression,
			CompressionLevel = CompressionLevel,
			Priority = Priority,
			Flags = 0,
			Hash = false,
			ExcludeHidden = false
		};
		build.Files.AddRange(CreateInputFiles(files));

		pakPath = Path.GetFullPath(pakPath);
		var directory = Path.GetDirectoryName(pakPath);
		Directory.CreateDirectory(directory);

		var tempPath = pakPath + TempExtension;
		var backupPath = pakPath + BackupExtension;

		try
		{
			using (var writer = PackageWriterFactory.Create(build, tempPath))
			{
				writer.Write();
			}

			Verify(tempPath, build.Files);

			if (File.Exists(pakPath))
			{
				File.Replace(tempPath, pakPath, backupPath, true);
			}
			else
			{
				File.Move(tempPath, pakPath);
			}
		}
		finally
		{
			TryDelete(tempPath);
		}
	}

	/// <summary>
	/// The pak entries for the given files, sorted by path. *.loca.xml files are converted to binary .loca, dropping the .xml,
	/// and *.lsf.lsx files are converted to binary .lsf, dropping the .lsx.
	/// </summary>
	public static List<PackageBuildInputFile> CreateInputFiles(IReadOnlyDictionary<string, string> files)
	{
		var results = new SortedDictionary<string, PackageBuildInputFile>(StringComparer.Ordinal);
		var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var kvp in files)
		{
			var path = MergePakFileReader.NormalizePath(kvp.Key);
			byte[] body;
			if (path.EndsWith(LocaXmlExtension, SCOMP))
			{
				path = path[..^".xml".Length];
				body = MergePakFileReader.ConvertXmlToLoca(kvp.Value ?? "");
			}
			else if (path.EndsWith(LsfLsxExtension, SCOMP))
			{
				path = path[..^".lsx".Length];
				body = MergePakFileReader.ConvertLsxToLsf(kvp.Value ?? "");
			}
			else
			{
				body = _utf8NoBom.GetBytes(kvp.Value ?? "");
			}

			if (String.IsNullOrEmpty(path) || !paths.Add(path))
			{
				throw new ArgumentException($"The merge patch has an empty or duplicate file path ({kvp.Key}).", nameof(files));
			}
			results.Add(path, PackageBuildInputFile.CreateFromBlob(body, path));
		}
		return results.Values.ToList();
	}

	private static void Verify(string pakPath, List<PackageBuildInputFile> expectedFiles)
	{
		var pr = new PackageReader();
		using var pak = pr.Read(pakPath);
		var names = pak.Files.Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
		if (pak.Files.Count != expectedFiles.Count || !expectedFiles.All(x => names.Contains(x.Path)))
		{
			throw new InvalidDataException($"The merge patch pak '{pakPath}' has {pak.Files.Count} files after writing, expected {expectedFiles.Count}.");
		}
	}

	private static void TryDelete(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error deleting '{path}':\n{ex}");
		}
	}

	public override string ToString() => $"[LslibMergePatchWriter] Version({Version}) Compression({Compression}) CompressionLevel({CompressionLevel}) Priority({Priority})";
}
