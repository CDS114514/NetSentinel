using Avalonia.Controls;
using NetSentinel.Services;

namespace NetSentinel.Views;

public partial class AboutView : UserControl
{
    public AboutView()
    {
        InitializeComponent();
        AboutVersionText.Text = $"v{AppInfo.Version}";
    }
}
