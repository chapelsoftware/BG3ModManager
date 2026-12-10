using DivinityModManager.ViewModels;

namespace DivinityModManager.Views;

public class ModConflictsWindowBase : HideWindowBase<ModConflictsWindowViewModel> { }

/// <summary>
/// Interaction logic for ModConflictsWindow.xaml
/// </summary>
public partial class ModConflictsWindow : ModConflictsWindowBase
{
	public ModConflictsWindow()
	{
		InitializeComponent();

		ViewModel = new ModConflictsWindowViewModel(AlertBar);

		this.WhenActivated(d =>
		{
			d(this.OneWayBind(ViewModel, vm => vm.Severities, v => v.SeverityComboBox.ItemsSource));
			d(this.Bind(ViewModel, vm => vm.MinimumSeverity, v => v.SeverityComboBox.SelectedItem));
			d(this.OneWayBind(ViewModel, vm => vm.Mods, v => v.ModComboBox.ItemsSource));
			d(this.Bind(ViewModel, vm => vm.SelectedMod, v => v.ModComboBox.SelectedItem));
			d(this.OneWayBind(ViewModel, vm => vm.Entries, v => v.ConflictsListView.ItemsSource));
			d(this.OneWayBind(ViewModel, vm => vm.StatusText, v => v.StatusTextBlock.Text));
			d(this.BindCommand(ViewModel, vm => vm.CopyReportCommand, v => v.CopyReportButton));
		});
	}
}
