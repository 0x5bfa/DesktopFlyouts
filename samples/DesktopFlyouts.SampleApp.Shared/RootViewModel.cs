// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DesktopFlyouts.SampleApp.Shared;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;

namespace DesktopFlyouts;

internal partial class RootViewModel : ObservableObject
{
	private bool _isModifiable;
	private string? _iconPath;
	private string? _tooltipText;
	private bool _isLightDismissEnabled = true;
	private bool _isSwipeToDismissEnabled;
	private double _swipeDismissThresholdValue = 80D;
	private int _selectedActivationModeIndex;
	private double _autoCloseDelaySecondsValue;
	private int _selectedPositionIndex;
	private int _selectedFlyoutExampleIndex;
	private double _flyoutWidthValue = 360D;
	private double _flyoutHeightValue = double.NaN;

	private FlyoutSampleConfiguration _sampleConfiguration = FlyoutSampleConfiguration.For(DesktopFlyoutSampleKind.StartMenu);
	private DesktopFlyoutSampleKind _sampleKind = DesktopFlyoutSampleKind.StartMenu;
	private int _selectedDirectionIndex;
	private int _selectedSeverityIndex;

	internal bool CanEditPosition
	{
		get
		{
			return _sampleConfiguration.CanEditPosition;
		}
	}

	internal bool CanEditDirection
	{
		get
		{
			return _sampleConfiguration.CanEditDirection;
		}
	}

	internal bool CanEditSeverity
	{
		get
		{
			return _sampleConfiguration.CanEditSeverity;
		}
	}

	internal bool IsTransferQueueSelected
	{
		get
		{
			return _sampleKind == DesktopFlyoutSampleKind.DataTemplate;
		}
	}

	internal string[] PopupDirections { get; } = ["Automatic", "From top", "From bottom", "From left", "From right"];
	internal string[] NotificationSeverities { get; } = ["Success", "Warning", "Error"];
	internal IRelayCommand AddTransferCommand { get; } = new RelayCommand(() => TrayIconManager.Default.UpdateTransferQueue(clearCompleted: false));
	internal IRelayCommand ClearCompletedTransfersCommand { get; } = new RelayCommand(() => TrayIconManager.Default.UpdateTransferQueue(clearCompleted: true));

	private static readonly DesktopFlyoutPopupDirection[] Directions =
	[
		DesktopFlyoutPopupDirection.Auto,
		DesktopFlyoutPopupDirection.TopToBottom,
		DesktopFlyoutPopupDirection.BottomToTop,
		DesktopFlyoutPopupDirection.LeftToRight,
		DesktopFlyoutPopupDirection.RightToLeft,
	];

	internal int SelectedDirectionIndex
	{
		get => _selectedDirectionIndex;
		set
		{
			if (value >= 0 && value < Directions.Length)
			{
				SetProperty(ref _selectedDirectionIndex, value);
			}
		}
	}

	internal int SelectedSeverityIndex
	{
		get => _selectedSeverityIndex;
		set
		{
			if (CanEditSeverity && value >= 0 && value < NotificationSeverities.Length &&
				SetProperty(ref _selectedSeverityIndex, value))
			{
				TrayIconManager.Default.SetNotificationSeverity(value);
			}
		}
	}

	internal bool IsModifiable
	{
		get => _isModifiable;
		private set => SetProperty(ref _isModifiable, value);
	}

	internal string? IconPath
	{
		get => _iconPath;
		set => SetProperty(ref _iconPath, value);
	}

	internal string? TooltipText
	{
		get => _tooltipText;
		set => SetProperty(ref _tooltipText, value);
	}

	internal bool IsLightDismissEnabled
	{
		get => _isLightDismissEnabled;
		set => SetProperty(ref _isLightDismissEnabled, value);
	}

	internal bool IsSwipeToDismissEnabled
	{
		get => _isSwipeToDismissEnabled;
		set => SetProperty(ref _isSwipeToDismissEnabled, value);
	}

	internal double SwipeDismissThresholdValue
	{
		get => _swipeDismissThresholdValue;
		set => SetProperty(ref _swipeDismissThresholdValue, value);
	}

	internal int SelectedActivationModeIndex
	{
		get => _selectedActivationModeIndex;
		set => SetProperty(ref _selectedActivationModeIndex, value);
	}

	internal double AutoCloseDelaySecondsValue
	{
		get => _autoCloseDelaySecondsValue;
		set => SetProperty(ref _autoCloseDelaySecondsValue, value);
	}

	internal int SelectedPositionIndex
	{
		get => _selectedPositionIndex;
		set => SetProperty(ref _selectedPositionIndex, value);
	}

	internal int SelectedFlyoutExampleIndex
	{
		get => _selectedFlyoutExampleIndex;
		set => SetProperty(ref _selectedFlyoutExampleIndex, value);
	}

	internal double FlyoutWidthValue
	{
		get => _flyoutWidthValue;
		set => SetProperty(ref _flyoutWidthValue, value);
	}

	internal double FlyoutHeightValue
	{
		get => _flyoutHeightValue;
		set => SetProperty(ref _flyoutHeightValue, value);
	}

#if UWP
	private bool _hasError;
	private string _errorMessage = string.Empty;

	internal bool HasError
	{
		get => _hasError;
		set => SetProperty(ref _hasError, value);
	}

	internal string ErrorMessage
	{
		get => _errorMessage;
		private set => SetProperty(ref _errorMessage, value);
	}
#endif

	public Dictionary<DesktopFlyoutWorkAreaPosition, string> FlyoutPositions { get; private set; } = [];
	public Dictionary<DesktopFlyoutActivationMode, string> ActivationModes { get; private set; } = [];
	public Dictionary<DesktopFlyoutSampleKind, string> FlyoutExamples { get; private set; } = [];

	public ICommand ToggleFlyoutOpenCommand { get; }

#if UWP_COREWINDOW
	internal RootViewModel(string? iconPath, string? tooltip)
	{
		_iconPath = iconPath;
		_tooltipText = tooltip;
#else
	internal RootViewModel()
	{
		var trayIcon = TrayIconManager.Default.SystemTrayIcon;
		_iconPath = trayIcon?.IconPath;
		_tooltipText = trayIcon?.Tooltip;
#endif

		ActivationModes.Add(DesktopFlyoutActivationMode.Activate, "Activate");
		ActivationModes.Add(DesktopFlyoutActivationMode.NoActivateOnOpen, "No activate on open");
		ActivationModes.Add(DesktopFlyoutActivationMode.NeverActivate, "Never activate");

		FlyoutExamples.Add(DesktopFlyoutSampleKind.StartMenu, "Start Menu");
		FlyoutExamples.Add(DesktopFlyoutSampleKind.ControlCenter, "Control Center");
		FlyoutExamples.Add(DesktopFlyoutSampleKind.AppNotification, "App Notification");
		FlyoutExamples.Add(DesktopFlyoutSampleKind.DesktopSwitchIndicator, "Desktop Switch Indicator");
		FlyoutExamples.Add(DesktopFlyoutSampleKind.NotificationCenter, "Notification Center");
		FlyoutExamples.Add(DesktopFlyoutSampleKind.Widgets, "Widgets");
		FlyoutExamples.Add(DesktopFlyoutSampleKind.DataTemplate, "Transfer Queue");

		FlyoutPositions.Add(DesktopFlyoutWorkAreaPosition.TopLeft, "Top left");
		FlyoutPositions.Add(DesktopFlyoutWorkAreaPosition.TopCenter, "Top center");
		FlyoutPositions.Add(DesktopFlyoutWorkAreaPosition.TopRight, "Top right");
		FlyoutPositions.Add(DesktopFlyoutWorkAreaPosition.LeftCenter, "Left center");
		FlyoutPositions.Add(DesktopFlyoutWorkAreaPosition.RightCenter, "Right center");
		FlyoutPositions.Add(DesktopFlyoutWorkAreaPosition.BottomLeft, "Bottom left");
		FlyoutPositions.Add(DesktopFlyoutWorkAreaPosition.BottomCenter, "Bottom center");
		FlyoutPositions.Add(DesktopFlyoutWorkAreaPosition.BottomRight, "Bottom right");
		ApplySampleConfiguration(DesktopFlyoutSampleKind.StartMenu);

		ToggleFlyoutOpenCommand = new RelayCommand(ExecuteToggleFlyoutOpenCommand);
#if UWP && !UWP_COREWINDOW
		TrayIconManager.Default.OperationFailed += (_, message) => ShowError(message);
		TrayIconManager.Default.SwitchFlyout(DesktopFlyoutSampleKind.StartMenu, GetSettings());
#endif
	}

	protected override void OnPropertyChanged(PropertyChangedEventArgs e)
	{
		base.OnPropertyChanged(e);
#if UWP
		try
		{
			ApplyPropertyChange(e.PropertyName);
		}
		catch (Exception exception)
		{
			ShowError(exception.Message);
		}
#else
		ApplyPropertyChange(e.PropertyName);
#endif
	}

	private void ApplyPropertyChange(string? propertyName)
	{
		switch (propertyName)
		{
			case nameof(IconPath):
#if UWP_COREWINDOW
				TrayIconManager.Default.SetIcon(IconPath ?? string.Empty);
#elif HAS_UNO
				if (System.IO.File.Exists(IconPath))
				{
					TrayIconManager.Default.SystemTrayIcon?.SetIcon(IconPath!);
				}
#else
				TrayIconManager.Default.SystemTrayIcon?.SetIcon(IconPath ?? string.Empty);
#endif
				break;
			case nameof(TooltipText):
#if UWP_COREWINDOW
				TrayIconManager.Default.SetTooltip(TooltipText ?? string.Empty);
#else
				TrayIconManager.Default.SystemTrayIcon?.Tooltip = TooltipText ?? string.Empty;
#endif
				break;
			case nameof(SelectedFlyoutExampleIndex):
				SelectFlyout();
				break;
			case nameof(IsLightDismissEnabled):
			case nameof(IsSwipeToDismissEnabled):
			case nameof(SwipeDismissThresholdValue):
			case nameof(SelectedActivationModeIndex):
			case nameof(AutoCloseDelaySecondsValue):
			case nameof(FlyoutWidthValue):
			case nameof(FlyoutHeightValue):
				UpdateSampleSettings();
				break;
		}
	}

	private void SelectFlyout()
	{
		if (SelectedFlyoutExampleIndex < 0 || SelectedFlyoutExampleIndex >= FlyoutExamples.Count)
		{
			return;
		}

		var example = FlyoutExamples.ElementAt(SelectedFlyoutExampleIndex).Key;
		ApplySampleConfiguration(example);
		TrayIconManager.Default.SwitchFlyout(example, GetSettings());
	}

#if UWP
	internal void ShowError(string message)
	{
		ErrorMessage = message;
		HasError = true;
	}
#endif

	private void ExecuteToggleFlyoutOpenCommand()
	{
#if UWP_COREWINDOW
		var useTrayAnchor = _sampleKind is DesktopFlyoutSampleKind.ControlCenter
			&& SelectedPositionIndex == (int)_sampleConfiguration.Position;
		TrayIconManager.Default.ToggleFlyout(GetPreviewPosition(), useTrayAnchor);
#else
		TrayIconManager.Default.ToggleFlyout(GetPreviewPosition());
#endif
	}

	private void ApplySampleConfiguration(DesktopFlyoutSampleKind kind)
	{
		_sampleKind = kind;
		_sampleConfiguration = FlyoutSampleConfiguration.For(kind);
		IsModifiable = _sampleConfiguration.CanEditBehavior;
		SelectedPositionIndex = (int)_sampleConfiguration.Position;
		SelectedDirectionIndex = Array.IndexOf(Directions, _sampleConfiguration.Direction);
		OnPropertyChanged(nameof(CanEditPosition));
		OnPropertyChanged(nameof(CanEditDirection));
		OnPropertyChanged(nameof(CanEditSeverity));
		OnPropertyChanged(nameof(IsTransferQueueSelected));
	}

	private FlyoutSampleSettings GetSettings()
	{
		return new(
		IsLightDismissEnabled,
		IsSwipeToDismissEnabled,
		SwipeDismissThresholdValue,
		SelectedActivationModeIndex >= 0 && SelectedActivationModeIndex < ActivationModes.Count
			? ActivationModes.ElementAt(SelectedActivationModeIndex).Key
			: DesktopFlyoutActivationMode.Activate,
		AutoCloseDelaySecondsValue,
		FlyoutWidthValue,
		FlyoutHeightValue);
	}

	private void UpdateSampleSettings()
	{
		if (IsModifiable)
		{
			TrayIconManager.Default.UpdateSettings(GetSettings());
		}
	}

	private DesktopFlyoutPosition GetPreviewPosition()
	{
		var position = CanEditPosition && SelectedPositionIndex >= 0 && SelectedPositionIndex < FlyoutPositions.Count
			? (DesktopFlyoutWorkAreaPosition)SelectedPositionIndex
			: _sampleConfiguration.Position;
		var direction = CanEditDirection ? Directions[SelectedDirectionIndex] : _sampleConfiguration.Direction;
		return DesktopFlyoutPosition.InWorkArea(position, DesktopFlyoutMonitorSelection.Cursor, direction);
	}
}
