using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Markup;

namespace AdvatechEtabsPlugin;

/// <summary>
/// Injects WPF-UI (lepoco/wpfui 4.3.0) ThemesDictionary and ControlsDictionary directly
/// onto the plugin Window so Fluent Design renders reliably inside CSI ETABS (no App.xaml).
/// </summary>
public static class FluentThemeHelper
{
    public static void ApplyToWindow(FrameworkElement root, ApplicationTheme theme = ApplicationTheme.Dark)
    {
        root.Resources.MergedDictionaries.Clear();
        root.Resources.MergedDictionaries.Add(new ThemesDictionary { Theme = theme });
        root.Resources.MergedDictionaries.Add(new ControlsDictionary());

        if (root is FluentWindow fw)
            fw.WindowBackdropType = WindowBackdropType.Mica;

        if (Application.Current != null)
        {
            try { ApplicationThemeManager.Apply(theme); }
            catch { /* Window-scoped dictionaries already applied */ }
        }
    }
}
