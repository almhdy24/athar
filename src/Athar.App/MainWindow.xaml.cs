using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using Athar.ViewModels;

namespace Athar.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        TourArgs? tour = TourArgs.Parse(Environment.GetCommandLineArgs());
        _vm = new MainViewModel(tour != null ? new TourPlatform(tour) : new WindowsPlatform());
        DataContext = _vm;
        if (tour != null) Loaded += async (_, _) => await RunTourAsync(tour);
        VersionText.Text = "الإصدار " + AppVersion();
    }

    /// <summary>Product version without the "+commit" suffix the SDK appends to InformationalVersion.</summary>
    private static string AppVersion()
    {
        string? v = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(v)) v = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "?";
        int plus = v.IndexOf('+');
        return plus >= 0 ? v[..plus] : v;
    }

    private void OnLinkNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception) { /* no browser registered; the address is visible in the UI */ }
        e.Handled = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_vm.Step is Step.Scanning or Step.Recovering)
        {
            var r = MessageBox.Show("العملية ما زالت جارية. هل تريد الإغلاق؟", "أثر", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            if (r != MessageBoxResult.Yes) { e.Cancel = true; return; }
        }
        _vm.Dispose();
        base.OnClosing(e);
    }

    private void OnHeaderClick(object sender, RoutedEventArgs e)
    {
        // OriginalSource is usually the text inside the header, so walk up to the header itself.
        DependencyObject? d = e.OriginalSource as DependencyObject;
        while (d != null && d is not System.Windows.Controls.GridViewColumnHeader)
            d = System.Windows.Media.VisualTreeHelper.GetParent(d);
        if (d is System.Windows.Controls.GridViewColumnHeader h && h.Tag is string key && Enum.TryParse(key, out SortKey k))
            _vm.Results.SortBy(k);
    }

    private void OnChanceChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_vm == null || sender is not System.Windows.Controls.ComboBox cb) return;
        _vm.Results.MinChance = cb.SelectedIndex switch { 1 => ChanceFilter.MediumUp, 2 => ChanceFilter.HighOnly, _ => ChanceFilter.Any };
    }

    private void OnCategoryChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_vm == null || sender is not System.Windows.Controls.ListBox lb) return;
        if (lb.SelectedItem is CategoryCount c) _vm.Results.CategoryFilter = c.Category;
    }
}
