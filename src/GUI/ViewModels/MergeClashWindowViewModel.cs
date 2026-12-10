using DivinityModManager.Models.Merging;
using DivinityModManager.Util.Merging;

using DynamicData.Binding;

namespace DivinityModManager.ViewModels;

/// <summary>
/// One mod's value in the step-through clash dialog, with a button to pick it.
/// </summary>
public class MergeClashOptionViewData
{
	public string ModUUID { get; set; }
	public string ModName { get; set; }
	public string Value { get; set; }
	public string ButtonText { get; set; }

	/// <summary>
	/// True for the mod loaded last, which wins if nobody decides.
	/// </summary>
	public bool IsLaterMod { get; set; }
	public RxCommandUnit PickCommand { get; set; }

	public override string ToString() => $"[MergeClashOptionViewData] ModName({ModName}) Value({Value})";
}

/// <summary>
/// The step-through dialog shown at Build time: one unresolved clash at a time, with each mod's value to pick from.
/// </summary>
public class MergeClashWindowViewModel : ReactiveObject
{
	private readonly List<MergeClash> _clashes = new List<MergeClash>();
	private readonly List<MergeClashChoice> _choices = new List<MergeClashChoice>();
	private Func<string, string> _getModName;
	private bool _isFinished;

	[Reactive] public int Index { get; private set; }
	[Reactive] public string ProgressText { get; private set; }
	[Reactive] public string RecordText { get; private set; }
	[Reactive] public string QuestionText { get; private set; }
	[Reactive] public string BaseValueText { get; private set; }
	[Reactive] public string ExplanationText { get; private set; }
	[Reactive] public string CustomValue { get; set; }

	public ObservableCollectionExtended<MergeClashOptionViewData> Options { get; } = new ObservableCollectionExtended<MergeClashOptionViewData>();

	/// <summary>
	/// The user's answers. Completed stays false if the dialog is closed or cancelled.
	/// </summary>
	public MergeClashResolution Resolution { get; private set; }

	public RxCommandUnit UseCustomValueCommand { get; private set; }
	public RxCommandUnit BackCommand { get; private set; }
	public RxCommandUnit UseLaterModForRestCommand { get; private set; }
	public RxCommandUnit CancelCommand { get; private set; }

	/// <summary>
	/// Set by the window to close itself.
	/// </summary>
	public Action CloseAction { get; set; }

	public void Load(IReadOnlyList<MergeClash> clashes, Func<string, string> getModName)
	{
		_clashes.Clear();
		_clashes.AddRange(clashes);
		_choices.Clear();
		_getModName = getModName;
		_isFinished = false;
		Resolution = new MergeClashResolution();
		ShowClash(0);
	}

	private string GetModName(MergeClash clash, string uuid)
	{
		var layer = clash.Record.Contenders.FirstOrDefault(x => x.ModUUID == uuid);
		if (layer != null && !String.IsNullOrEmpty(layer.ModName))
		{
			return layer.ModName;
		}
		return _getModName?.Invoke(uuid) ?? uuid;
	}

	private void ShowClash(int index)
	{
		if (index >= _clashes.Count)
		{
			Finish(true, false);
			return;
		}
		Index = index;
		var clash = _clashes[index];
		var field = clash.Field;
		ProgressText = $"Clash {index + 1} of {_clashes.Count}";
		RecordText = $"{MergePatchReportFormatter.GetRecordTitle(clash.Record)} ({MergePatchReportFormatter.GetKindLabel(clash.Record.Kind)})";
		QuestionText = $"The mods set {MergePatchReportFormatter.GetFieldLabel(clash.Record, field)} differently. Which value should the patch use?";
		BaseValueText = MergePatchReportFormatter.FormatValue(field.BaseValue);
		ExplanationText = field.Explanation ?? "";
		CustomValue = field.MergedValue ?? field.BaseValue ?? "";

		var laterMod = MergeClashResolver.GetLaterModUUID(field);
		var options = field.ModValues.Select(x =>
		{
			var name = GetModName(clash, x.Key);
			var option = new MergeClashOptionViewData
			{
				ModUUID = x.Key,
				ModName = name,
				Value = MergePatchReportFormatter.FormatValue(x.Value),
				ButtonText = $"Use {name}",
				IsLaterMod = x.Key == laterMod
			};
			option.PickCommand = ReactiveCommand.Create(() => Pick(option.ModUUID, null));
			return option;
		}).ToList();

		using (Options.SuspendNotifications())
		{
			Options.Clear();
			Options.AddRange(options);
		}
	}

	private void Pick(string modUUID, string customValue)
	{
		var clash = _clashes[Index];
		_choices.RemoveAll(x => x.Clash == clash);
		_choices.Add(new MergeClashChoice { Clash = clash, ChosenModUUID = modUUID ?? "", CustomValue = customValue });
		ShowClash(Index + 1);
	}

	/// <summary>
	/// Called when the window closes. Closing it without finishing is the same as Cancel.
	/// </summary>
	public void OnClosing()
	{
		if (!_isFinished)
		{
			_isFinished = true;
			Resolution = new MergeClashResolution { Completed = false, Choices = _choices.ToList() };
		}
	}

	private void Finish(bool completed, bool useLaterModForRest)
	{
		_isFinished = true;
		Resolution = new MergeClashResolution
		{
			Completed = completed,
			UseLaterModForRest = useLaterModForRest,
			Choices = _choices.ToList()
		};
		CloseAction?.Invoke();
	}

	public MergeClashWindowViewModel()
	{
		Resolution = new MergeClashResolution();
		ProgressText = "";
		RecordText = "";
		QuestionText = "";
		BaseValueText = "";
		ExplanationText = "";
		CustomValue = "";

		UseCustomValueCommand = ReactiveCommand.Create(() => Pick("", CustomValue ?? ""));
		BackCommand = ReactiveCommand.Create(() =>
		{
			var clash = _clashes[Index - 1];
			_choices.RemoveAll(x => x.Clash == clash);
			ShowClash(Index - 1);
		}, this.WhenAnyValue(x => x.Index, i => i > 0));
		UseLaterModForRestCommand = ReactiveCommand.Create(() => Finish(true, true));
		CancelCommand = ReactiveCommand.Create(() => Finish(false, false));
	}
}
