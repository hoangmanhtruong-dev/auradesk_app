using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using OmniWidget.Packs.Base.ViewModels;

namespace OmniWidget.Packs.Base.Views;

public partial class DigitalClockWidgetView : UserControl
{
    private DigitalClockWidgetViewModel? _subscribedVm;

    public DigitalClockWidgetView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SubscribeToViewModel(DataContext as DigitalClockWidgetViewModel);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        UnsubscribeFromViewModel();
        SnapToRest();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            UnsubscribeFromViewModel();
            SubscribeToViewModel(e.NewValue as DigitalClockWidgetViewModel);
        }
    }

    private void SubscribeToViewModel(DigitalClockWidgetViewModel? vm)
    {
        if (_subscribedVm == vm) return;
        UnsubscribeFromViewModel();

        if (vm != null)
        {
            _subscribedVm = vm;
            _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void UnsubscribeFromViewModel()
    {
        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedVm = null;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DigitalClockWidgetViewModel.TimeSeconds))
        {
            if (Dispatcher.CheckAccess())
            {
                AnimateSecondsTick();
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(AnimateSecondsTick));
            }
        }
        else if (e.PropertyName == nameof(DigitalClockWidgetViewModel.IsFrozen))
        {
            if (Dispatcher.CheckAccess())
            {
                HandleFrozenStateChanged();
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(HandleFrozenStateChanged));
            }
        }
    }

    private void HandleFrozenStateChanged()
    {
        if (DataContext is DigitalClockWidgetViewModel { IsFrozen: true })
        {
            SnapToRest();
        }
    }

    private void AnimateSecondsTick()
    {
        if (DataContext is not DigitalClockWidgetViewModel vm || vm.IsFrozen)
        {
            SnapToRest();
            return;
        }

        var targetElement = (UIElement?)SecondsText ?? SecondsStampBorder;
        if (targetElement == null)
            return;

        // One-shot subtle opacity tick on smallest possible element (seconds text/stamp), 20 FPS Timeline cap
        var opacityAnim = new DoubleAnimation
        {
            From = 0.72,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(110),
            FillBehavior = FillBehavior.Stop
        };
        Timeline.SetDesiredFrameRate(opacityAnim, 20);

        targetElement.Opacity = 1.0;
        targetElement.BeginAnimation(OpacityProperty, opacityAnim, HandoffBehavior.SnapshotAndReplace);
    }

    private void SnapToRest()
    {
        if (SecondsText != null)
        {
            SecondsText.BeginAnimation(OpacityProperty, null);
            SecondsText.Opacity = 1.0;
        }

        if (SecondsStampBorder != null)
        {
            SecondsStampBorder.BeginAnimation(OpacityProperty, null);
            SecondsStampBorder.Opacity = 1.0;
        }
    }
}
