using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using OmniWidget.UI.Themes;

namespace OmniWidget.UI.Controls;

/// <summary>
/// Dedicated high-fidelity Frosted & Liquid Glass container control for Lumen-style widgets and Bento cards.
/// Provides a 1px specular highlight border, multi-layer semi-transparent glass backing,
/// optional wallpaper chameleon tint, customizable corner curvature, and Gaming Mode freezing.
/// </summary>
public class LumenGlassPanel : ContentControl
{
    private static readonly LinearGradientBrush DefaultSpecularBrush;
    private static readonly SolidColorBrush DefaultGlassBackgroundBrush;

    static LumenGlassPanel()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(typeof(LumenGlassPanel)));

        var specular = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        specular.GradientStops.Add(new GradientStop(Color.FromArgb(89, 255, 255, 255), 0.0)); // 35% opacity
        specular.GradientStops.Add(new GradientStop(Color.FromArgb(26, 255, 255, 255), 0.5)); // 10% opacity
        specular.GradientStops.Add(new GradientStop(Color.FromArgb(38, 255, 255, 255), 1.0)); // 15% opacity
        specular.Freeze();
        DefaultSpecularBrush = specular;

        DefaultGlassBackgroundBrush = FrozenSolidColorBrushPool.GetBrush(230, 8, 8, 12); // #E608080C
    }

    public static readonly DependencyProperty CornerRadiusProperty =
        DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius), typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(new CornerRadius(20), FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty GlassBackgroundProperty =
        DependencyProperty.Register(nameof(GlassBackground), typeof(Brush), typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnGlassBackgroundChanged));

    public static readonly DependencyProperty ChameleonTintProperty =
        DependencyProperty.Register(nameof(ChameleonTint), typeof(Brush), typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SpecularBorderBrushProperty =
        DependencyProperty.Register(nameof(SpecularBorderBrush), typeof(Brush), typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSpecularBorderBrushChanged));

    public static readonly DependencyProperty IsGamingFrozenProperty =
        DependencyProperty.Register(nameof(IsGamingFrozen), typeof(bool), typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(false, OnIsGamingFrozenChanged));

    public static readonly DependencyProperty ShowSpecularBorderProperty =
        DependencyProperty.Register(nameof(ShowSpecularBorder), typeof(bool), typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, OnShowSpecularBorderChanged));

    // Internal read-only DependencyProperties for template binding with reactive updates
    private static readonly DependencyPropertyKey EffectiveGlassBackgroundPropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(EffectiveGlassBackground), typeof(Brush), typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty EffectiveGlassBackgroundProperty =
        EffectiveGlassBackgroundPropertyKey.DependencyProperty;

    private static readonly DependencyPropertyKey EffectiveSpecularBorderPropertyKey =
        DependencyProperty.RegisterReadOnly(nameof(EffectiveSpecularBorder), typeof(Brush), typeof(LumenGlassPanel),
            new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty EffectiveSpecularBorderProperty =
        EffectiveSpecularBorderPropertyKey.DependencyProperty;

    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public Brush? GlassBackground
    {
        get => (Brush?)GetValue(GlassBackgroundProperty);
        set => SetValue(GlassBackgroundProperty, value);
    }

    public Brush? ChameleonTint
    {
        get => (Brush?)GetValue(ChameleonTintProperty);
        set => SetValue(ChameleonTintProperty, value);
    }

    public Brush? SpecularBorderBrush
    {
        get => (Brush?)GetValue(SpecularBorderBrushProperty);
        set => SetValue(SpecularBorderBrushProperty, value);
    }

    public bool IsGamingFrozen
    {
        get => (bool)GetValue(IsGamingFrozenProperty);
        set => SetValue(IsGamingFrozenProperty, value);
    }

    public bool ShowSpecularBorder
    {
        get => (bool)GetValue(ShowSpecularBorderProperty);
        set => SetValue(ShowSpecularBorderProperty, value);
    }

    public Brush EffectiveGlassBackground => (Brush)GetValue(EffectiveGlassBackgroundProperty);
    public Brush EffectiveSpecularBorder => (Brush)GetValue(EffectiveSpecularBorderProperty);

    public LumenGlassPanel()
    {
        UpdateEffectiveGlassBackground();
        UpdateEffectiveSpecularBorder();

        Template = CreateDefaultTemplate();
        SnapsToDevicePixels = true;
    }

    private static void OnGlassBackgroundChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LumenGlassPanel panel)
        {
            panel.UpdateEffectiveGlassBackground();
        }
    }

    private static void OnSpecularBorderBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LumenGlassPanel panel)
        {
            panel.UpdateEffectiveSpecularBorder();
        }
    }

    private static void OnShowSpecularBorderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LumenGlassPanel panel)
        {
            panel.UpdateEffectiveSpecularBorder();
        }
    }

    private void UpdateEffectiveGlassBackground()
    {
        SetValue(EffectiveGlassBackgroundPropertyKey, GlassBackground ?? DefaultGlassBackgroundBrush);
    }

    private void UpdateEffectiveSpecularBorder()
    {
        var brush = ShowSpecularBorder
            ? (SpecularBorderBrush ?? DefaultSpecularBrush)
            : Brushes.Transparent;
        SetValue(EffectiveSpecularBorderPropertyKey, brush);
    }

    private static void OnIsGamingFrozenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LumenGlassPanel panel && (bool)e.NewValue)
        {
            // On freeze: ensure no rendering invalidation loop or unneeded visual caches
            panel.ClearValue(RenderTransformProperty);
        }
    }

    private ControlTemplate CreateDefaultTemplate()
    {
        var template = new ControlTemplate(typeof(LumenGlassPanel));

        var rootGrid = new FrameworkElementFactory(typeof(Grid));
        rootGrid.SetValue(Grid.SnapsToDevicePixelsProperty, true);

        // 1. Specular Border & Base Glass Chassis
        var shellBorder = new FrameworkElementFactory(typeof(Border), "PART_ShellBorder");
        shellBorder.SetBinding(Border.CornerRadiusProperty, new Binding(nameof(CornerRadius))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        shellBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        shellBorder.SetBinding(Border.BorderBrushProperty, new Binding(nameof(EffectiveSpecularBorder))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        shellBorder.SetBinding(Border.BackgroundProperty, new Binding(nameof(EffectiveGlassBackground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        shellBorder.SetValue(Border.SnapsToDevicePixelsProperty, true);

        // 2. Chameleon Tint Layer (if provided)
        var tintBorder = new FrameworkElementFactory(typeof(Border), "PART_TintBorder");
        tintBorder.SetBinding(Border.CornerRadiusProperty, new Binding(nameof(CornerRadius))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        tintBorder.SetBinding(Border.BackgroundProperty, new Binding(nameof(ChameleonTint))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        tintBorder.SetValue(Border.OpacityProperty, 0.15);
        tintBorder.SetValue(Border.IsHitTestVisibleProperty, false);

        // 3. Content Presenter
        var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
        contentPresenter.SetBinding(ContentPresenter.ContentProperty, new Binding(nameof(Content))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        contentPresenter.SetBinding(ContentPresenter.ContentTemplateProperty, new Binding(nameof(ContentTemplate))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        contentPresenter.SetBinding(ContentPresenter.MarginProperty, new Binding(nameof(Padding))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });

        rootGrid.AppendChild(shellBorder);
        rootGrid.AppendChild(tintBorder);
        rootGrid.AppendChild(contentPresenter);

        template.VisualTree = rootGrid;
        return template;
    }
}
