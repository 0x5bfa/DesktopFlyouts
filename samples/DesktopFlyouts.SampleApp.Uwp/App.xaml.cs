// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Markup;

namespace DesktopFlyouts;

public sealed partial class App : Application, IXamlMetadataProvider
{
	private IXamlMetadataProvider? _metadata;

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

	private IXamlMetadataProvider Metadata => _metadata ??= CreateIslandMetadata();

	private static IXamlMetadataProvider CreateIslandMetadata()
	{
		// The sample provider is generated after the first XAML compiler pass.
		const string provider = "DesktopFlyouts.DesktopFlyouts_SampleApp_Uwp_XamlTypeInfo.XamlMetaDataProvider, DesktopFlyouts.SampleApp.Uwp";
		return (IXamlMetadataProvider)Activator.CreateInstance(Type.GetType(provider, throwOnError: true)!)!;
	}

}
