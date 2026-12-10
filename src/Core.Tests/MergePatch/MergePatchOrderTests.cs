using DivinityModManager.Util.Merging;

using Xunit;

namespace DivinityModManager.Tests.MergePatch;

public class MergePatchOrderTests
{
	private static List<string> Pin(params string[] order)
	{
		return MergePatchOrder.PinPatch(order, x => x == "Patch", x => x == "CF");
	}

	[Fact]
	public void PatchMovesToEnd()
	{
		Assert.Equal(new[] { "A", "B", "C", "Patch" }, Pin("A", "Patch", "B", "C"));
	}

	[Fact]
	public void CompatibilityFrameworkStaysAfterPatch()
	{
		Assert.Equal(new[] { "A", "B", "Patch", "CF" }, Pin("CF", "A", "Patch", "B"));
		Assert.Equal(new[] { "A", "B", "Patch", "CF" }, Pin("A", "B", "CF", "Patch"));
	}

	[Fact]
	public void WithoutPatch_OrderUnchanged()
	{
		Assert.Equal(new[] { "CF", "A", "B" }, Pin("CF", "A", "B"));
	}

	[Fact]
	public void IsPinned()
	{
		Assert.True(MergePatchOrder.IsPinned(new[] { "A", "Patch", "CF" }, x => x == "Patch", x => x == "CF"));
		Assert.True(MergePatchOrder.IsPinned(new[] { "CF", "A" }, x => x == "Patch", x => x == "CF"));
		Assert.False(MergePatchOrder.IsPinned(new[] { "Patch", "A" }, x => x == "Patch", x => x == "CF"));
		Assert.False(MergePatchOrder.IsPinned(new[] { "A", "CF", "Patch" }, x => x == "Patch", x => x == "CF"));
	}

	private static List<string> Inputs(params string[] order)
	{
		return MergePatchOrder.GetInputOrder(order, x => x == "Patch", x => x == "CF");
	}

	[Fact]
	public void InputOrder_RemovesPatch()
	{
		Assert.Equal(new[] { "A", "CF" }, Inputs("A", "Patch", "CF"));
	}

	[Fact]
	public void InputOrder_CompatibilityFrameworkLastWithoutPatch()
	{
		Assert.Equal(new[] { "A", "B", "CF" }, Inputs("A", "CF", "B"));
	}

	[Fact]
	public void InputOrder_UnchangedByAddingAndPinningPatch()
	{
		// First build: the patch isn't in the order yet
		var before = Inputs("A", "CF", "B");
		// Adding the patch pins it, moving CF after it
		var pinned = Pin("A", "CF", "B", "Patch");
		Assert.Equal(new[] { "A", "B", "Patch", "CF" }, pinned);
		Assert.Equal(before, Inputs(pinned.ToArray()));
	}
}
