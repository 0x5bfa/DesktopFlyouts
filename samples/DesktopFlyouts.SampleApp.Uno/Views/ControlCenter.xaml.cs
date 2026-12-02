using Microsoft.UI.Xaml;

namespace DesktopFlyouts;

public sealed partial class ControlCenter : DesktopFlyout
{
	public ControlCenter()
	{
		InitializeComponent();
	}

	private void CollapseFirstIslandButton_Click(object sender, RoutedEventArgs e)
	{
		FirstIsland.Visibility = Visibility.Collapsed;
	}

	private void CollapseSecondIslandButton_Click(object sender, RoutedEventArgs e)
	{
		SecondIsland.Visibility = Visibility.Collapsed;
	}

	private void CollapseThirdIslandButton_Click(object sender, RoutedEventArgs e)
	{
		ThirdIsland.Visibility = Visibility.Collapsed;
	}
}
