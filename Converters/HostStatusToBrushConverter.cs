using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using NetSentinel.Models;

namespace NetSentinel.Converters;

public sealed class HostStatusToBrushConverter : IValueConverter
{
    private static readonly IBrush AliveBrush = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush OfflineBrush = new SolidColorBrush(Color.Parse("#7C8EA3"));
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#FB7185"));
    private static readonly IBrush SkippedBrush = new SolidColorBrush(Color.Parse("#FBBF24"));
    private static readonly IBrush PendingBrush = new SolidColorBrush(Color.Parse("#94A3B8"));

    public static IBrush BrushFor(HostStatus status) => status switch
    {
        HostStatus.Alive => AliveBrush,
        HostStatus.Offline => OfflineBrush,
        HostStatus.Error => ErrorBrush,
        HostStatus.Skipped => SkippedBrush,
        _ => PendingBrush
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is HostStatus status
            ? BrushFor(status)
            : OfflineBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
