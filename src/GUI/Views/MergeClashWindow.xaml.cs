using AdonisUI.Controls;

using DivinityModManager.ViewModels;

using System.Windows;

namespace DivinityModManager.Views;

/// <summary>
/// A modal window (unlike HideWindowBase, it closes rather than hides).
/// </summary>
public class MergeClashWindowBase : AdonisWindow, IViewFor<MergeClashWindowViewModel>
{
	public static readonly DependencyProperty ViewModelProperty =
		DependencyProperty.Register("ViewModel",
		typeof(MergeClashWindowViewModel),
		typeof(MergeClashWindowBase),
		new PropertyMetadata(null));

	public MergeClashWindowViewModel ViewModel
	{
		get => (MergeClashWindowViewModel)GetValue(ViewModelProperty);
		set => SetValue(ViewModelProperty, value);
	}

	object IViewFor.ViewModel
	{
		get => ViewModel;
		set => ViewModel = (MergeClashWindowViewModel)value;
	}
}

/// <summary>
/// Interaction logic for MergeClashWindow.xaml
/// </summary>
public partial class MergeClashWindow : MergeClashWindowBase
{
	public MergeClashWindow()
	{
		InitializeComponent();

		ViewModel = new MergeClashWindowViewModel();
		ViewModel.CloseAction = Close;
		Closing += (o, e) => ViewModel.OnClosing();

		this.WhenActivated(d =>
		{
			d(this.OneWayBind(ViewModel, vm => vm.ProgressText, v => v.ProgressTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.RecordText, v => v.RecordTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.QuestionText, v => v.QuestionTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.BaseValueText, v => v.BaseValueTextBox.Text));
			d(this.OneWayBind(ViewModel, vm => vm.ExplanationText, v => v.ExplanationTextBlock.Text));
			d(this.OneWayBind(ViewModel, vm => vm.Options, v => v.OptionsItemsControl.ItemsSource));
			d(this.Bind(ViewModel, vm => vm.CustomValue, v => v.CustomValueTextBox.Text));
			d(this.BindCommand(ViewModel, vm => vm.UseCustomValueCommand, v => v.UseCustomValueButton));
			d(this.BindCommand(ViewModel, vm => vm.BackCommand, v => v.BackButton));
			d(this.BindCommand(ViewModel, vm => vm.UseLaterModForRestCommand, v => v.UseLaterModForRestButton));
			d(this.BindCommand(ViewModel, vm => vm.CancelCommand, v => v.CancelButton));
		});
	}
}
