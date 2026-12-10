using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.MergePatch;

public class MergePatchFingerprintTests
{
	private static MergePatchInput Input(string uuid, ulong version = 1, long size = 100, long ticks = 1000)
	{
		return new MergePatchInput
		{
			UUID = uuid,
			Name = uuid,
			Version = version,
			PakPath = $"C:/Mods/{uuid}.pak",
			PakFingerprints = new List<MergeInputFingerprint>
			{
				new MergeInputFingerprint { FilePath = $"C:/Mods/{uuid}.pak", Size = size, LastWriteTimeUtc = new DateTime(ticks, DateTimeKind.Utc) }
			}
		};
	}

	private static string Fingerprint(IEnumerable<MergePatchInput> order, string baseGame = "base", string rules = "1", string decisions = "d")
	{
		return MergePatchFingerprint.GetInputFingerprint(order, baseGame, rules, decisions, "1.0");
	}

	[Fact]
	public void SameInputs_SameFingerprint()
	{
		Assert.Equal(Fingerprint(new[] { Input("A"), Input("B") }), Fingerprint(new[] { Input("A"), Input("B") }));
		Assert.Equal(16, Fingerprint(new[] { Input("A") }).Length);
	}

	[Fact]
	public void EachInputChangesFingerprint()
	{
		var original = Fingerprint(new[] { Input("A"), Input("B") });
		Assert.NotEqual(original, Fingerprint(new[] { Input("B"), Input("A") }));
		Assert.NotEqual(original, Fingerprint(new[] { Input("A"), Input("B", version: 2) }));
		Assert.NotEqual(original, Fingerprint(new[] { Input("A"), Input("B", size: 101) }));
		Assert.NotEqual(original, Fingerprint(new[] { Input("A"), Input("B", ticks: 1001) }));
		Assert.NotEqual(original, Fingerprint(new[] { Input("A") }));
		Assert.NotEqual(original, Fingerprint(new[] { Input("A"), Input("B") }, baseGame: "base2"));
		Assert.NotEqual(original, Fingerprint(new[] { Input("A"), Input("B") }, rules: "2"));
		Assert.NotEqual(original, Fingerprint(new[] { Input("A"), Input("B") }, decisions: "e"));
	}

	[Fact]
	public void PakHashIsIgnored()
	{
		var a = Input("A");
		var b = Input("A");
		b.PakFingerprints[0].Hash = "0123456789abcdef";
		Assert.Equal(Fingerprint(new[] { a }), Fingerprint(new[] { b }));
	}

	[Fact]
	public void DecisionsFingerprint_IgnoresOrderAndTime()
	{
		var d1 = new MergeDecision { RecordId = "StatsEntry:A", FieldName = "Cooldown", ChosenModUUID = "m1", DecidedAt = DateTimeOffset.UnixEpoch };
		var d2 = new MergeDecision { RecordId = "StatsEntry:B", FieldName = "Damage", CustomValue = "1d6", DecidedAt = DateTimeOffset.UnixEpoch };
		var d1Later = new MergeDecision { RecordId = "StatsEntry:A", FieldName = "Cooldown", ChosenModUUID = "m1", DecidedAt = DateTimeOffset.Now };
		Assert.Equal(MergePatchFingerprint.GetDecisionsFingerprint(new[] { d1, d2 }), MergePatchFingerprint.GetDecisionsFingerprint(new[] { d2, d1Later }));

		var changed = new MergeDecision { RecordId = "StatsEntry:A", FieldName = "Cooldown", ChosenModUUID = "m2" };
		Assert.NotEqual(MergePatchFingerprint.GetDecisionsFingerprint(new[] { d1, d2 }), MergePatchFingerprint.GetDecisionsFingerprint(new[] { changed, d2 }));
	}

	[Fact]
	public void ContentHash_IgnoresOrder()
	{
		var a = new Dictionary<string, string> { { "a.txt", "1" }, { "b.txt", "2" } };
		var b = new Dictionary<string, string> { { "b.txt", "2" }, { "a.txt", "1" } };
		var c = new Dictionary<string, string> { { "a.txt", "1" }, { "b.txt", "3" } };
		Assert.Equal(MergePatchFingerprint.GetContentHash(a), MergePatchFingerprint.GetContentHash(b));
		Assert.NotEqual(MergePatchFingerprint.GetContentHash(a), MergePatchFingerprint.GetContentHash(c));
	}

	[Fact]
	public void ContenderFingerprint_DistinguishesNullAndEmpty()
	{
		var values = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("m1", "") };
		var nullValues = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("m1", null) };
		Assert.NotEqual(MergePatchFingerprint.GetContenderFingerprint("x", values), MergePatchFingerprint.GetContenderFingerprint("x", nullValues));
		Assert.NotEqual(MergePatchFingerprint.GetContenderFingerprint(null, values), MergePatchFingerprint.GetContenderFingerprint("", values));
	}
}
