// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Markup;

namespace DesktopFlyouts;

public sealed partial class App : Application, IXamlMetadataProvider
{
	private IXamlMetadataProvider? _metadata;

	internal App()
	{
		InitializeComponent();
	}

	protected override void OnLaunched(LaunchActivatedEventArgs args)
	{
		TrayIconManager.Default.Initialize();
	}

	IXamlType IXamlMetadataProvider.GetXamlType(Type type)
	{
		return Metadata.GetXamlType(type);
	}

	IXamlType IXamlMetadataProvider.GetXamlType(string fullName)
	{
		return Metadata.GetXamlType(fullName);
	}

	XmlnsDefinition[] IXamlMetadataProvider.GetXmlnsDefinitions()
	{
		return Metadata.GetXmlnsDefinitions();
	}

	private IXamlMetadataProvider Metadata
	{
		get
		{
			return _metadata ??= new DesktopFlyouts_Uwp_XamlTypeInfo.XamlMetaDataProvider();
		}
	}
}
