using DivinityModManager.ViewModels;

namespace DivinityModManager.Views;

public class MergePatchWindowBase : HideWindowBase<MergePatchWindowViewModel> { }

/// <summary>
/// Interaction logic for MergePatchWindow.xaml
/// </summary>
public partial class MergePatchWindow : MergePatchWindowBase
{
	public MergePatchWindow(MergePatchViewData data)
	{
		InitializeComponent();

		ViewModel = new MergePatchWindowViewModel(data, AlertBar);
		ViewModel.OwnerWindow = this;

		RecordsTreeView.SelectedItemChanged += (o, e) =>
		{
			if (e.NewValue is MergeRecordViewData record)
			{
				ViewModel.SelectedRecord = record;
			}
		};

		// Merge when the window is first shown; later, only when the user clicks Refresh or Build
		IsVisibleChanged += (o, e) =>
		{
			if (IsVisible && ViewModel.Analysis == null && ViewModel.IsEnabled)
			{
				ViewModel.AnalyzeCommand.Execute().Subscribe();
			}
		};

		this.WhenActivated(d =>
		{
			d(this.OneWayBind(ViewModel, vm => vm.Groups, v => v.RecordsTreeView.ItemsSource));
			d(this.OneWayBind(ViewModel, vm => vm.Columns, v => v.ColumnsItemsControl.ItemsSource));
			d(this.OneWayBind(ViewModel, vm => vm.Fields, v => v.FieldsListBox.ItemsSource));
			d(this.Bind(ViewModel, vm => vm.SelectedField, v => v.FieldsListBox.SelectedItem));
			d(this.OneWayBind(ViewModel, vm => vm.Mods, v => v.ModComboBox.ItemsSource));
			d(this.Bind(ViewModel, vm => vm.SelectedMod, v => v.ModComboBox.SelectedItem));
			d(this.Bind(ViewModel, vm => vm.ShowNeedsDecisionOnly, v => v.NeedsDecisionOnlyCheckBox.IsChecked));
			d(this.OneWayBind(ViewModel, vm => vm.PatchStateText, v => v.PatchStateTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.SummaryText, v => v.SummaryTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.RecordExplanation, v => v.RecordExplanationTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.SelectedField.Explanation, v => v.FieldExplanationTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.SelectedField.Items, v => v.ListItemsItemsControl.ItemsSource));
			d(this.OneWayBind(ViewModel, vm => vm.FieldDetailsVisibility, v => v.FieldDetailsPanel.Visibility));
			d(this.OneWayBind(ViewModel, vm => vm.ListItemsVisibility, v => v.ListItemsScrollViewer.Visibility));
			d(this.Bind(ViewModel, vm => vm.CustomValue, v => v.CustomValueTextBox.Text));
			d(this.OneWayBind(ViewModel, vm => vm.OutputFiles, v => v.OutputFilesComboBox.ItemsSource));
			d(this.Bind(ViewModel, vm => vm.SelectedOutputFile, v => v.OutputFilesComboBox.SelectedItem));
			d(this.OneWayBind(ViewModel, vm => vm.SelectedOutputFile.Text, v => v.OutputFileTextBox.Text));
			d(this.OneWayBind(ViewModel, vm => vm.BusyVisibility, v => v.BusyPanel.Visibility));
			d(this.OneWayBind(ViewModel, vm => vm.ProgressValue, v => v.BusyProgressBar.Value));
			d(this.OneWayBind(ViewModel, vm => vm.ProgressText, v => v.ProgressTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.SafetyText, v => v.SafetyTextBlock.Text));

			d(this.BindCommand(ViewModel, vm => vm.AnalyzeCommand, v => v.AnalyzeButton));
			d(this.BindCommand(ViewModel, vm => vm.BuildCommand, v => v.BuildButton));
			d(this.BindCommand(ViewModel, vm => vm.CancelCommand, v => v.CancelButton));
			d(this.BindCommand(ViewModel, vm => vm.PreviewFilesCommand, v => v.PreviewFilesButton));
			d(this.BindCommand(ViewModel, vm => vm.CopyReportCommand, v => v.CopyReportButton));
			d(this.BindCommand(ViewModel, vm => vm.ExportPatchCommand, v => v.ExportPatchButton));
			d(this.BindCommand(ViewModel, vm => vm.ImportPatchCommand, v => v.ImportPatchButton));
			d(this.BindCommand(ViewModel, vm => vm.DisableCommand, v => v.DisableButton));
			d(this.BindCommand(ViewModel, vm => vm.DeleteCommand, v => v.DeleteButton));
			d(this.BindCommand(ViewModel, vm => vm.UseCustomValueCommand, v => v.UseCustomValueButton));
			d(this.BindCommand(ViewModel, vm => vm.ForgetDecisionCommand, v => v.ForgetDecisionButton));

			d(ViewModel.WhenAnyValue(x => x.OutputFiles.Count).Where(c => c > 0).Subscribe(_ => DetailsTabControl.SelectedIndex = 1));
		});
	}
}
