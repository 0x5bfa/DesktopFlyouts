// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using DesktopFlyouts.SampleApp.Shared;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
#endif

namespace DesktopFlyouts;

public sealed partial class DataTemplateFlyout
{
	private TransferSelector? _templates;
	private TransferTemplate _active = TransferTemplate.CompactCompleted;

	internal void SetTemplate(TransferTemplate template)
	{
		if (_active == template)
		{
			return;
		}

		_templates ??= (TransferSelector)IslandTemplateSelector!;
		IslandTemplateSelector = null;
		IslandTemplate = template switch
		{
			TransferTemplate.Detailed => _templates.Detailed,
			TransferTemplate.Compact => _templates.Compact,
			_ => null,
		};
		if (template == TransferTemplate.CompactCompleted)
		{
			IslandTemplateSelector = _templates;
		}
		_active = template;
	}
}

public sealed partial class TransferSelector : DataTemplateSelector
{
	public DataTemplate Detailed { get; set; } = null!;
	public DataTemplate Compact { get; set; } = null!;

	protected override DataTemplate SelectTemplateCore(object item) =>
		item is SampleIslandData { Progress: 100 } ? Compact : Detailed;

	protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}
