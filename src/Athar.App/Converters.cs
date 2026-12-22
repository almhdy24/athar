using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Athar.Core.Model;
using Athar.ViewModels;

namespace Athar.App;

/// <summary>Visible when the current wizard step equals the parameter (e.g. "Results"). Scanning/Recovering share panels via "Scanning|Recovering".</summary>
public sealed class StepToVisibility : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string current = value?.ToString() ?? "";
        string[] wanted = (parameter?.ToString() ?? "").Split('|');
        return Array.IndexOf(wanted, current) >= 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InverseBoolToVisibility : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ChanceToBrush : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string key = value is Chance c ? c switch
        {
            Chance.High => "Success",
            Chance.Medium => "Accent",
            Chance.Low => "Warning",
            _ => "Danger",
        } : "Text";
        return Application.Current.Resources[key];
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class BytesToImage : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not byte[] data || data.Length == 0) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 600;
            bmp.StreamSource = new MemoryStream(data);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; } // damaged image: the message text explains
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NullToCollapsed : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value == null ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class StepIndexToBrush : IValueConverter
{
    /// <summary>value = current step number, parameter = this indicator's number.</summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        int cur = value is int i ? i : 0;
        int me = int.Parse(parameter.ToString()!, CultureInfo.InvariantCulture);
        return Application.Current.Resources[me == cur ? "Accent" : me < cur ? "Success" : "Disabled"];
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
