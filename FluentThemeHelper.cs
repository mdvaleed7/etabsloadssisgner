using System.Windows;
using System.Windows.Controls;
using Control = System.Windows.Controls.Control;
using SystemColors = System.Windows.SystemColors;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace OptiStruct.LoadsDesigner;

public enum ApplicationTheme { Dark, Light }

// Only framework WPF controls and resources: no third-party global metadata registration.
public static class FluentThemeHelper
{
    public static void ApplyToWindow(FrameworkElement root, ApplicationTheme theme = ApplicationTheme.Dark)
    {
        bool dark = theme == ApplicationTheme.Dark;
        SolidColorBrush Brush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r,g,b));
            brush.Freeze(); return brush;
        }
        var canvas = dark ? Brush(18,25,35) : Brush(230,236,243);
        var surface = dark ? Brush(32,41,54) : Brush(246,248,250);
        var text = dark ? Brush(244,247,252) : Brush(23,32,43);
        var muted = dark ? Brush(190,202,218) : Brush(68,82,100);
        var separator = dark ? Brush(76,94,116) : Brush(156,172,190);
        // Stock selection controls retain light chrome. Keep their text dark in
        // both plugin themes instead of inheriting pale text from the dark window.
        var stockInk = Brush(23,32,43);
        var stockPaper = Brush(249,250,252);
        foreach (Type type in new[] { typeof(System.Windows.Controls.ComboBox), typeof(System.Windows.Controls.ComboBoxItem),
            typeof(System.Windows.Controls.ListBox), typeof(System.Windows.Controls.ListBoxItem) })
        {
            var selection = new Style(type);
            selection.Setters.Add(new Setter(Control.ForegroundProperty, stockInk));
            if (type == typeof(System.Windows.Controls.ListBox))
                selection.Setters.Add(new Setter(Control.BackgroundProperty, stockPaper));
            root.Resources[type] = selection;
        }
        var buttonFill = dark ? Brush(48,63,81) : Brush(222,233,246);
        var header = new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader));
        header.Setters.Add(new Setter(Control.BackgroundProperty, buttonFill));
        header.Setters.Add(new Setter(Control.ForegroundProperty, text));
        header.Setters.Add(new Setter(Control.BorderBrushProperty, separator));
        header.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8,4,8,4)));
        root.Resources[typeof(System.Windows.Controls.Primitives.DataGridColumnHeader)] = header;

        var accent = dark ? Brush(65,90,130) : Brush(192,218,250);
        var input = dark ? Brush(23,33,46) : Brush(255,255,255);
        root.Resources["PluginCanvas"] = canvas;
        root.Resources["PluginSurface"] = surface;
        root.Resources["PluginText"] = text;
        root.Resources["PluginMuted"] = muted;
        root.Resources["PluginControl"] = buttonFill;
        root.Resources["PluginAccent"] = accent;
        root.Resources["PluginInput"] = input;
        root.Resources["CardStrokeColorDefaultBrush"] = separator;
        if (root is Window window)
        {
            window.SetResourceReference(Window.BackgroundProperty, "PluginCanvas");
            window.SetResourceReference(Window.ForegroundProperty, "PluginText");
        }
        root.Resources[SystemColors.WindowBrushKey] = input;
        root.Resources[SystemColors.WindowTextBrushKey] = text;
        root.Resources[SystemColors.ControlBrushKey] = buttonFill;
        root.Resources[SystemColors.ControlTextBrushKey] = text;
        root.Resources[SystemColors.HighlightBrushKey] = accent;
        root.Resources[SystemColors.HighlightTextBrushKey] = text;

        var button = new Style(typeof(System.Windows.Controls.Button));
        button.Setters.Add(new Setter(Control.BackgroundProperty, buttonFill));
        button.Setters.Add(new Setter(Control.ForegroundProperty, text));
        button.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10,5,10,5)));
        button.Setters.Add(new Setter(Control.BorderBrushProperty, separator));
        root.Resources[typeof(System.Windows.Controls.Button)] = button;
        var editor = new Style(typeof(System.Windows.Controls.TextBox));
        editor.Setters.Add(new Setter(Control.BackgroundProperty, input));
        editor.Setters.Add(new Setter(Control.ForegroundProperty, text));
        editor.Setters.Add(new Setter(Control.BorderBrushProperty, separator));
        editor.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(5,3,5,3)));
        root.Resources[typeof(System.Windows.Controls.TextBox)] = editor;
    }
}