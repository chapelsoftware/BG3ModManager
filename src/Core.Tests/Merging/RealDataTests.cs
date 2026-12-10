using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.Merging;

/// <summary>
/// Local-only checks against real game or mod files, which can't be committed.
/// Set BG3MM_MERGE_SAMPLES to a folder of extracted files (keeping their pak paths) to run them; otherwise they pass without checking anything.
/// </summary>
public class RealDataTests
{
	private static IEnumerable<string> GetSampleFiles()
	{
		var folder = Environment.GetEnvironmentVariable("BG3MM_MERGE_SAMPLES");
		if (String.IsNullOrEmpty(folder) || !Directory.Exists(folder))
		{
			return Enumerable.Empty<string>();
		}
		return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal);
	}

	private static string GetPakPath(string file)
	{
		var path = file.Replace('\\', '/');
		var index = path.IndexOf("/Public/");
		if (index < 0)
		{
			index = path.IndexOf("/Localization/");
		}
		return index >= 0 ? path.Substring(index + 1) : path;
	}

	[Fact]
	public void RealFiles_RoundTrip()
	{
		foreach (var file in GetSampleFiles())
		{
			var path = GetPakPath(file);
			var kind = MergeRecordExtractor.GetKind(path);
			if (kind == null)
			{
				continue;
			}

			var text = File.ReadAllText(file);
			var records = MergeRecordExtractor.ReadFile(path, text);
			if (records.Count == 0)
			{
				continue;
			}

			List<MergeRecord> back;
			if (kind == MergeRecordKind.StatsEntry)
			{
				var written = StatsTxtWriter.Write(records);
				back = StatsTxtReader.Read(written, path);
				// Larian's files hold nothing else and use the writer's layout.
				var lines = text.Split('\n').Select(x => x.TrimEnd('\r')).Where(x => x.Length > 0).ToList();
				if (text.Contains("\r\n") && lines.All(x => x.StartsWith("new entry ") || x.StartsWith("type ") || x.StartsWith("using ") || x.StartsWith("data ")))
				{
					Assert.True(text == written, $"Layout differs: {path}");
				}
			}
			else if (kind == MergeRecordKind.LocaHandle)
			{
				back = LocaRecordReader.Read(LocaRecordWriter.Write(records), path);
			}
			else if (kind == MergeRecordKind.TreasureTable || kind == MergeRecordKind.Equipment || kind == MergeRecordKind.ItemCombo)
			{
				var written = kind == MergeRecordKind.TreasureTable ? TreasureTableWriter.Write(records)
					: kind == MergeRecordKind.Equipment ? EquipmentTxtWriter.Write(records) : ItemCombosTxtWriter.Write(records);
				back = MergeRecordExtractor.ReadFile(path, written);
				Assert.True(text == written, $"Layout differs: {path}");
			}
			else
			{
				var region = records[0].Region;
				var written = LsxRecordWriter.Write(region, records, LsxRecordReader.ReadVersion(text));
				back = LsxRecordReader.Read(written, path);
				// Larian's own files use the same layout, so a file holding only one supported region comes back unchanged.
				if (text.Contains("    <version") && records.All(x => x.Region == region) && !text.Contains("<attribute id=\"MergedInto\""))
				{
					var expectedLines = text.Replace("\r\n", "\n").Split('\n');
					var actualLines = written.Replace("\r\n", "\n").Split('\n');
					var line = Enumerable.Range(0, Math.Min(expectedLines.Length, actualLines.Length)).FirstOrDefault(x => expectedLines[x] != actualLines[x], -1);
					Assert.True(line < 0 && expectedLines.Length == actualLines.Length, $"Layout differs: {path} line {line + 1}: {(line >= 0 ? expectedLines[line] + " | " + actualLines[line] : "length")}");
				}
			}

			Assert.True(records.Count == back.Count, $"Record count differs: {path}");
			for (var i = 0; i < records.Count; i++)
			{
				Assert.True(LayeredRecordStore.AreEquivalent(records[i], back[i]), $"{records[i].Id} differs: {path}");
			}
		}
	}
}
