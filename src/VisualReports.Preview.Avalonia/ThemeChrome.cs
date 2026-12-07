using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace VisualReports.Preview.Avalonia;

/// <summary>
/// Translates historical *application chrome* colors to a dark palette. Call only on
/// interface regions; never on a composed report page or editable report surface.
/// Native Fluent controls without explicit colors continue using Avalonia theme resources.
/// </summary>
public static class ThemeChrome
{
    // Existing Designer/Dashboard/Preview chrome colors. Each pair works in either
    // direction so a live Light->Dark->System switch is reversible.
    private static readonly (string Light, string Dark)[] Backgrounds =
    [
        ("#F4F6F9", "#171D26"), ("#F4F6FA", "#171D26"),
        ("#F5F7FA", "#202C39"), ("#E8EDF3", "#344457"),
        ("#DBE1E8", "#4C5B6C"), ("#F7F9FB", "#202B38"),
        ("#F8FAFC", "#222D3A"), ("#FFFFFF", "#253242"),
        ("#EBF3FA", "#344255"), ("#E4F0FD", "#253E56"),
        ("#F2F5F9", "#171D26"), ("#DEE5ED", "#273340"),
        ("#D7DEE6", "#526175"), ("#DCE4EB", "#4C5B6C"),
        ("#DCE3EB", "#4C5B6C"), ("#DEE3EB", "#4C5B6C"),
        ("#C8D4DF", "#526175"), ("#CEDDEB", "#526175"),
        ("#D4DCE8", "#526175"), ("#B8D7F5", "#526A88")
    ];
    private static readonly (string Light, string Dark)[] TextColors =
    [
        ("#000000", "#EDF3FB"), ("#243041", "#EDF3FB"), ("#273647", "#E3EAF4"),
        ("#193653", "#E3EAF4"), ("#183858", "#E3EAF4"),
        ("#12213A", "#EEF2F8"), ("#48546B", "#BCC9D9"),
        ("#49566D", "#BCC9D9"), ("#284663", "#B7D2EE"),
        ("#183B61", "#D8EBFF"), ("#172B45", "#E3EAF4"),
        ("#68798A", "#AEBFD1"), ("#696969", "#BFCAD8"),
        ("#234764", "#CEDFF5"), ("#8C9CA9", "#9DACBE"),
        ("#8B0000", "#FFB8B8"), ("#B22222", "#FFB8B8")
    ];

    /// <summary>Restyle only fixed-color chrome, excluding report canvases and swatches.</summary>
    public static void Apply(Control root, bool dark, params Control[] exclude)
    {
        var skipped = new HashSet<Control>(exclude);
        var visited = new HashSet<Control>();
        Visit(root);
        void Visit(Control control)
        {
            if (skipped.Contains(control) || !visited.Add(control)) return;
            if (control is Shape icon)
            {
                icon.Stroke = Recolor(icon.Stroke, TextColors, dark);
                icon.Fill = Recolor(icon.Fill, TextColors, dark);
            }
            switch (control)
            {
                // Native Fluent container foreground/background defaults are not
                // consistently re-resolved on every Windows theme transition.
                // Make the editable navigation lists contrast-safe independent of
                // the starting Windows appearance; leave selection/hover templates
                // and their keyboard focus visuals to Fluent.
                case ListBox list:
                    list.Background = Brush.Parse(dark ? "#253242" : "#FFFFFF");
                    list.Foreground = Brush.Parse(dark ? "#EDF3FB" : "#243041");
                    break;
                case ComboBoxItem choice:
                    choice.Foreground = Brush.Parse(dark ? "#EDF3FB" : "#243041");
                    break;
                case ListBoxItem item:
                    item.Foreground = Brush.Parse(dark ? "#EDF3FB" : "#243041");
                    break;
                // Fluent 12.1.2 paints DISABLED popup menu labels using a
                // template ContentPresenter brush, not MenuItem.Foreground.
                // Scope these resource overrides to the application Menu so
                // every popup item (including delayed realization) sees them.
                // Preserve disabled/selection semantics and native hover/focus.
                case Menu menu:
                    var disabledMenuText = Brush.Parse(dark ? "#BCC9D9" : "#566277");
                    menu.Resources["MenuFlyoutItemForegroundDisabled"] = disabledMenuText;
                    menu.Resources["MenuFlyoutItemKeyboardAcceleratorTextForegroundDisabled"] = disabledMenuText;
                    break;
                // Menus and tab headers may be realized only after the theme
                // changes, so set the owner's inherited foreground explicitly.
                // Do not override hover, selected or disabled backgrounds.
                case MenuItem menuItem:
                    menuItem.Foreground = Brush.Parse(dark ? "#EDF3FB" : "#243041");
                    break;
                case TabItem tabItem:
                    tabItem.Foreground = Brush.Parse(dark ? "#EDF3FB" : "#243041");
                    break;
                case ComboBox combo:
                    combo.Foreground = Brush.Parse(dark ? "#EDF3FB" : "#243041");
                    combo.Background = Brush.Parse(dark ? "#253242" : "#FFFFFF");
                    break;
                case Panel panel:
                    panel.Background = Recolor(panel.Background, Backgrounds, dark);
                    break;
                case Border border:
                    border.Background = Recolor(border.Background, Backgrounds, dark);
                    border.BorderBrush = Recolor(border.BorderBrush, Backgrounds, dark);
                    break;
                case TextBlock label:
                    // Fluent controls handle their own themes, but historical
                    // bare TextBlocks may otherwise inherit black in dark UI.
                    label.Foreground = label.Foreground is null
                        ? new SolidColorBrush(Color.Parse(dark ? "#E3EAF4" : "#243041"))
                        : Recolor(label.Foreground, TextColors, dark);
                    break;
                case TemplatedControl templated:
                    templated.Background = Recolor(templated.Background, Backgrounds, dark);
                    templated.BorderBrush = Recolor(templated.BorderBrush, Backgrounds, dark);
                    templated.Foreground = Recolor(templated.Foreground, TextColors, dark);
                    break;
            }
            // Walk the *declared* content tree as well as the realized visuals.
            // Many sample cards and newly opened dialogs have not yet been attached
            // to the visual tree when their first theme is selected.
            if (control is Panel p)
                foreach (var child in p.Children.OfType<Control>()) Visit(child);
            else if (control is Border b && b.Child is Control borderChild)
                Visit(borderChild);
            else if (control is ContentControl cc && cc.Content is Control content)
                Visit(content);
            if (control is ItemsControl items)
                foreach (var child in items.Items.OfType<Control>()) Visit(child);
            foreach (var child in control.GetVisualChildren().OfType<Control>()) Visit(child);
        }
    }

    private static IBrush? Recolor(IBrush? brush, (string Light, string Dark)[] palette, bool dark)
    {
        if (brush is not ISolidColorBrush solid) return brush;
        // Preserve transparency and never substitute colors in artwork or report content.
        foreach (var (light, darkValue) in palette)
        {
            var original = Color.Parse(light);
            var alternate = Color.Parse(darkValue);
            if (solid.Color != original && solid.Color != alternate) continue;
            var desired = dark ? alternate : original;
            return solid.Color == desired ? brush : new SolidColorBrush(desired);
        }
        return brush;
    }
}
