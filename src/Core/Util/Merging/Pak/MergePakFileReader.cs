using LSLib.LS;
using LSLib.LS.Enums;

using System.Text;

namespace DivinityModManager.Util.Merging.Pak;

/// <summary>
/// Reads pak entries as the text the merge patch works with, using LSLib for the binary formats.
/// </summary>
public static class MergePakFileReader
{
	private static readonly StringComparison SCOMP = StringComparison.OrdinalIgnoreCase;

	// The same parameters DivinityModDataLoader uses to load resources.
	private static readonly ResourceLoadParameters _loadParams = ResourceLoadParameters.FromGameVersion(Game.BaldursGate3);
	private static readonly ResourceConversionParameters _conversionParams = ResourceConversionParameters.FromGameVersion(Game.BaldursGate3);

	private static readonly string[] _binaryResourceExtensions = [".lsf", ".lsfx", ".lsbc", ".lsbs", ".lsb"];

	/// <summary>
	/// The folders under Public/&lt;Folder&gt;/ whose files the merge patch reads.
	/// </summary>
	public static readonly string[] MergeDataFolders = ["Progressions", "Lists", "ClassDescriptions", "Feats", "ActionResourceDefinitions"];

	/// <summary>
	/// Uses / as the separator and drops any leading separator, as paths are stored in paks.
	/// </summary>
	public static string NormalizePath(string path)
	{
		if (String.IsNullOrEmpty(path))
		{
			return "";
		}
		return path.Replace('\\', '/').TrimStart('/');
	}

	/// <summary>
	/// True for the files the merge patch reads: Public/*/Stats/Generated/Data/*.txt, the .lsx/.lsf files in the MergeDataFolders,
	/// and the .loca files of the given language.
	/// </summary>
	public static bool IsMergeDataPath(string path, string language = "English")
	{
		path = NormalizePath(path);
		var parts = path.Split('/');
		if (parts.Length >= 3 && parts[0].Equals("Localization", SCOMP))
		{
			return parts[1].Equals(language, SCOMP) && path.EndsWith(".loca", SCOMP);
		}
		if (parts.Length < 4 || !parts[0].Equals("Public", SCOMP))
		{
			return false;
		}
		if (parts.Length == 6 && parts[2].Equals("Stats", SCOMP) && parts[3].Equals("Generated", SCOMP) && parts[4].Equals("Data", SCOMP))
		{
			return path.EndsWith(".txt", SCOMP);
		}
		if (MergeDataFolders.Any(x => x.Equals(parts[2], SCOMP)))
		{
			return path.EndsWith(".lsx", SCOMP) || path.EndsWith(".lsf", SCOMP);
		}
		return false;
	}

	/// <summary>
	/// Reads a pak entry as text: .lsf (and the other binary resource formats) converted to LSX XML, .loca converted to loca XML,
	/// and anything else decoded as UTF-8. Returns null if the entry is a deletion or can't be read.
	/// </summary>
	public static string ReadText(PackagedFileInfo file)
	{
		if (file == null || file.IsDeletion())
		{
			return null;
		}

		try
		{
			byte[] data;
			using (var stream = file.CreateContentReader())
			{
				using var ms = new MemoryStream();
				stream.CopyTo(ms);
				data = ms.ToArray();
			}

			var extension = Path.GetExtension(file.Name);
			if (_binaryResourceExtensions.Any(x => x.Equals(extension, SCOMP)))
			{
				return ConvertResourceToLsx(data, ResourceUtils.ExtensionToResourceFormat(file.Name));
			}
			else if (extension.Equals(".loca", SCOMP))
			{
				return ConvertLocaToXml(data);
			}
			return DecodeText(data);
		}
		catch (Exception ex)
		{
			DivinityApp.Log($"Error reading '{file.Name}' from '{file.Package?.PackagePath}':\n{ex}");
		}
		return null;
	}

	/// <summary>
	/// Converts an LSF/LSB resource to LSX XML, the way LSLib's converter saves LSX for BG3.
	/// </summary>
	public static string ConvertResourceToLsx(byte[] data, ResourceFormat format)
	{
		Resource resource;
		using (var input = new MemoryStream(data))
		{
			resource = ResourceUtils.LoadResource(input, format, _loadParams);
		}

		using var output = new MemoryStream();
		var writer = new LSXWriter(output)
		{
			Version = _conversionParams.LSX,
			PrettyPrint = _conversionParams.PrettyPrint
		};
		_conversionParams.ToSerializationSettings(writer.SerializationSettings, resource);
		writer.Write(resource);
		return DecodeText(output.ToArray());
	}

	/// <summary>
	/// Converts a binary .loca file to loca XML (contentList/content elements).
	/// </summary>
	public static string ConvertLocaToXml(byte[] data)
	{
		LocaResource resource;
		using (var input = new MemoryStream(data))
		{
			resource = LocaUtils.Load(input, LocaFormat.Loca);
		}

		using var output = new MemoryStream();
		var writer = new LocaXmlWriter(output);
		writer.Write(resource);
		return DecodeText(output.ToArray());
	}

	/// <summary>
	/// Converts loca XML back to a binary .loca file.
	/// </summary>
	public static byte[] ConvertXmlToLoca(string xml)
	{
		LocaResource resource;
		using (var input = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
		{
			resource = LocaUtils.Load(input, LocaFormat.Xml);
		}

		using var output = new MemoryStream();
		var writer = new LocaWriter(output);
		writer.Write(resource);
		return output.ToArray();
	}

	/// <summary>
	/// Converts LSX text to a binary .lsf file, using the same BG3 settings LSLib uses when saving resources.
	/// </summary>
	public static byte[] ConvertLsxToLsf(string lsx)
	{
		Resource resource;
		using (var input = new MemoryStream(Encoding.UTF8.GetBytes(lsx)))
		{
			resource = ResourceUtils.LoadResource(input, ResourceFormat.LSX, _loadParams);
		}

		using var output = new MemoryStream();
		var writer = new LSFWriter(output)
		{
			Version = _conversionParams.LSF,
			MetadataFormat = _conversionParams.MetadataFormat ?? resource.MetadataFormat ?? LSFMetadataFormat.None,
			Compression = _conversionParams.Compression,
			CompressionLevel = _conversionParams.CompressionLevel
		};
		writer.Write(resource);
		return output.ToArray();
	}

	/// <summary>
	/// Decodes UTF-8 text, dropping a byte order mark if there is one.
	/// </summary>
	private static string DecodeText(byte[] data)
	{
		using var stream = new MemoryStream(data);
		using var reader = new StreamReader(stream, Encoding.UTF8, true);
		return reader.ReadToEnd();
	}
}
