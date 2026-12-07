using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Media;
using VisualReports.Preview.Avalonia;

var root = Path.Combine(Path.GetTempPath(), "visualreports-appearance-qa-" + Guid.NewGuid().ToString("N"));
var path = Path.Combine(root, "preferences.json");
int pass = 0;
void Assert(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAIL: " + description);
    Console.WriteLine("PASS: " + description); pass++;
}
try
{
    Assert(AppearancePreferences.LoadFrom(path) == AppearanceMode.System, "missing preference follows Windows");
    foreach (var mode in Enum.GetValues<AppearanceMode>())
    {
        Assert(AppearancePreferences.TrySaveTo(path, mode, out var error),
            $"persist {mode}: {error}");
        Assert(AppearancePreferences.LoadFrom(path) == mode, $"restore {mode} after restart");
    }
    Assert(!Directory.EnumerateFiles(root, "*.tmp").Any(), "atomic save leaves no temporary files");
    File.WriteAllText(path, "not json");
    Assert(AppearancePreferences.LoadFrom(path) == AppearanceMode.System, "corrupt JSON falls back safely");
    File.WriteAllText(path, JsonSerializer.Serialize(new { Appearance = "Solarized" }));
    Assert(AppearancePreferences.LoadFrom(path) == AppearanceMode.System, "unknown theme falls back safely");
    File.WriteAllText(path, JsonSerializer.Serialize(new { Appearance = "999" }));
    Assert(AppearancePreferences.LoadFrom(path) == AppearanceMode.System, "invalid numeric theme falls back safely");
    Assert(!AppearancePreferences.TrySaveTo(path, (AppearanceMode)999, out _), "invalid theme cannot be saved");
    // The app theme must have readable, reversible native-control colors in
    // both the Designer and Dashboard, even on platforms that hold on to the
    // previous Fluent colors after an appearance change. Report art is exempt.
    var sections = new ListBox { ItemsSource = new[] { "Header", "Detail" } };
    var fields = new ListBox { ItemsSource = new[] { "CustomerId" } };
    var tabs = new TabControl { Items = { new TabItem { Header = "Design" }, new TabItem { Header = "Layout preview" } } };
    var menuItem = new MenuItem { Header = "Preferences..." };
    var disabledEditItem = new MenuItem { Header = "Undo", IsEnabled = false };
    var disabledFormatItem = new MenuItem { Header = "Align left", IsEnabled = false };
    var editMenu = new MenuItem { Header = "Edit", Items = { disabledEditItem, menuItem } };
    var formatMenu = new MenuItem { Header = "Format", Items = { disabledFormatItem } };
    var menu = new Menu { Items = { editMenu, formatMenu } };
    var picker = new ComboBox { Items = { "Inches", "Millimeters" } };
    var reportTitle = new TextBlock { Text = "Customer List", Foreground = Brush.Parse("#173B59") };
    var reportPage = new Border { Background = Brushes.White, Child = reportTitle };
    var view = new StackPanel { Children = { sections, fields, tabs, menu, picker, reportPage } };
    static string Rgb(IBrush? brush) => brush is ISolidColorBrush solid
        ? solid.Color.ToString().ToUpperInvariant() : "<none>";
    static string DisabledMenuColor(Menu menu, string resource) =>
        menu.Resources.TryGetValue(resource, out var value) ? Rgb(value as IBrush) : "<missing>";
    static double Contrast(string foreground, string background)
    {
        var a = Color.Parse(foreground);
        var b = Color.Parse(background);
        static double Lum(Color color)
        {
            static double Channel(byte value)
            {
                var x = value / 255.0;
                return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
        }
        var x = Lum(a); var y = Lum(b);
        return (Math.Max(x,y) + 0.05) / (Math.Min(x,y) + 0.05);
    }
    ThemeChrome.Apply(view, dark: true, reportPage);
    Assert(Rgb(sections.Background) == "#FF253242" && Rgb(fields.Background) == "#FF253242",
        "dark lists have dark backgrounds on every host");
    Assert(Contrast("#EDF3FB", "#253242") >= 4.5 &&
           Rgb(sections.Foreground) == "#FFEDF3FB" && Rgb(fields.Foreground) == "#FFEDF3FB",
        "dark report navigation foreground meets text contrast");
    Assert(Rgb(menuItem.Foreground) == "#FFEDF3FB" &&
           tabs.Items.OfType<TabItem>().All(t => Rgb(t.Foreground) == "#FFEDF3FB") &&
           Rgb(picker.Foreground) == "#FFEDF3FB",
        "dark menu, tab and picker labels are readable");
    Assert(DisabledMenuColor(menu, "MenuFlyoutItemForegroundDisabled") == "#FFBCC9D9" &&
           DisabledMenuColor(menu, "MenuFlyoutItemKeyboardAcceleratorTextForegroundDisabled") == "#FFBCC9D9" &&
           Contrast("#BCC9D9", "#253242") >= 4.5,
        "dark disabled popup headers and accelerators use a readable template brush");
    Assert(!disabledEditItem.IsEnabled && !disabledFormatItem.IsEnabled && menuItem.IsEnabled &&
           editMenu.IsEnabled && formatMenu.IsEnabled,
        "disabled commands remain disabled without hiding Edit/Format or enabled Preferences");
    Assert(Rgb(reportTitle.Foreground) == "#FF173B59" &&
           reportPage.Background is ISolidColorBrush pageBrush && pageBrush.Color == Colors.White,
        "dark application theme does not recolor designed report");
    ThemeChrome.Apply(view, dark: false, reportPage);
    Assert(Contrast("#243041", "#FFFFFF") >= 4.5 &&
           sections.Background is ISolidColorBrush lightList && lightList.Color == Colors.White &&
           Rgb(sections.Foreground) == "#FF243041" &&
           Rgb(menuItem.Foreground) == "#FF243041" &&
           Rgb(tabs.Items.OfType<TabItem>().First().Foreground) == "#FF243041" &&
           Rgb(picker.Foreground) == "#FF243041",
        "light theme restores contrasting controls after dark");
    Assert(DisabledMenuColor(menu, "MenuFlyoutItemForegroundDisabled") == "#FF566277" &&
           DisabledMenuColor(menu, "MenuFlyoutItemKeyboardAcceleratorTextForegroundDisabled") == "#FF566277" &&
           Contrast("#566277", "#FFFFFF") >= 4.5,
        "light disabled popup headers and accelerators retain readable contrast");
    ThemeChrome.Apply(view, dark: true, reportPage);
    Assert(Rgb(sections.Background) == "#FF253242" && Rgb(menuItem.Foreground) == "#FFEDF3FB" &&
           DisabledMenuColor(menu, "MenuFlyoutItemForegroundDisabled") == "#FFBCC9D9" &&
           !disabledEditItem.IsEnabled && !disabledFormatItem.IsEnabled,
        "light-to-dark round trip has no stale disabled colors or changed command authority");
    Console.WriteLine($"Appearance preference regression: {pass}/{pass} PASS");
}
finally
{
    try { Directory.Delete(root, recursive: true); }
    catch (IOException) { }
    catch (UnauthorizedAccessException) { }
}
