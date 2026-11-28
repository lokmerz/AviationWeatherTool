using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AviationWeatherTool.Resources.Settings;

internal static class AppFontSettings
{
    private sealed record TypographyBaseline(double FontSize);

    private static readonly ConditionalWeakTable<FrameworkElement, TypographyBaseline> Baselines = new();
    private static string _fontFamily = "Segoe UI";
    private static double _fontSize = 15;
    private static double _appliedScale = 1;

    internal static string FontFamily => _fontFamily;
    internal static double FontSize => _fontSize;
    internal static event EventHandler? Changed;

    internal static void Load(AppSettings settings)
    {
        _fontFamily = ResolveFontFamily(settings.FontFamily);
        _fontSize = NormalizeFontSize(settings.FontSize);
    }

    internal static void Apply(AppSettings settings)
    {
        Load(settings);
        if (Application.Current is { } application)
        {
            foreach (Window window in application.Windows)
            {
                ApplyToWindow(window, updateAppliedScale: false);
            }
        }

        _appliedScale = _fontSize / 12d;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    internal static void ApplyToWindow(Window window, bool updateAppliedScale = true, bool captureUnscaledBaseline = false)
    {
        var elements = EnumerateVisualTree(window)
            .Where(element => element is Control or TextBlock)
            .Where(element => element.Name is not ("FontPreviewTitle" or "FontPreviewBody"))
            .ToList();
        foreach (var element in elements)
        {
            GetBaseline(element, captureUnscaledBaseline);
        }

        var font = new FontFamily(_fontFamily);
        var scale = _fontSize / 12d;
        foreach (var element in elements)
        {
            SetFontFamily(element, font);
            SetFontSize(element, GetBaseline(element, captureUnscaledBaseline).FontSize * scale);
        }

        if (updateAppliedScale)
        {
            _appliedScale = scale;
        }
    }

    internal static void ApplyToLoadedElement(FrameworkElement element)
    {
        if (element is not (Control or TextBlock) || element.Name is "FontPreviewTitle" or "FontPreviewBody") return;

        var scale = _fontSize / 12d;
        SetFontFamily(element, new FontFamily(_fontFamily));
        SetFontSize(element, GetBaseline(element, captureUnscaledBaseline: false).FontSize * scale);
    }

    private static TypographyBaseline GetBaseline(FrameworkElement element, bool captureUnscaledBaseline)
    {
        return Baselines.GetValue(element, current =>
        {
            var property = current is Control ? Control.FontSizeProperty : TextBlock.FontSizeProperty;
            var inheritsFromScaledParent = DependencyPropertyHelper.GetValueSource(current, property).BaseValueSource == BaseValueSource.Inherited;
            var divisor = captureUnscaledBaseline || !inheritsFromScaledParent ? 1 : _appliedScale;
            return new TypographyBaseline(GetFontSize(current) / divisor);
        });
    }

    private static double GetFontSize(FrameworkElement element) => element switch
    {
        Control control => control.FontSize,
        TextBlock textBlock => textBlock.FontSize,
        _ => 12
    };

    private static void SetFontFamily(FrameworkElement element, FontFamily fontFamily)
    {
        switch (element)
        {
            case Control control:
                control.FontFamily = fontFamily;
                break;
            case TextBlock textBlock:
                textBlock.FontFamily = fontFamily;
                break;
        }
    }

    private static void SetFontSize(FrameworkElement element, double fontSize)
    {
        switch (element)
        {
            case Control control:
                control.FontSize = fontSize;
                break;
            case TextBlock textBlock:
                textBlock.FontSize = fontSize;
                break;
        }
    }

    private static List<FrameworkElement> EnumerateVisualTree(DependencyObject root)
    {
        var elements = new List<FrameworkElement>();
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is FrameworkElement element)
            {
                elements.Add(element);
            }

            var childCount = VisualTreeHelper.GetChildrenCount(current);
            for (var index = childCount - 1; index >= 0; index--)
            {
                pending.Push(VisualTreeHelper.GetChild(current, index));
            }
        }

        return elements;
    }

    private static string ResolveFontFamily(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            try
            {
                return new FontFamily(value).Source;
            }
            catch (ArgumentException)
            {
                // Fall back to the standard UI font for invalid persisted values.
            }
        }

        return "Segoe UI";
    }

    private static double NormalizeFontSize(double value) =>
        double.IsFinite(value) ? Math.Clamp(Math.Round(value), 15, 24) : 15;
}
