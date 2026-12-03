using System.Windows;
using Xplore.Core.Localization;
using Xplore.Core.Operations;

namespace Xplore.App;

// An element of a batch operation failed: Try again, Skip (on to the next failure) or Cancel (leave this and all later failures).
public partial class FailureWindow : Window
{
    public FailureWindow(string item, string error, int number, int total)
    {
        InitializeComponent();
        Title = Loc.Get("App.Name");
        Message.Text = Loc.Format("Batch.Failed", item);
        Error.Text = error;
        Counter.Text = total > 1 ? Loc.Format("Batch.FailureCount", number, total) : "";
        Counter.Visibility = total > 1 ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) => RetryButton.Focus();
    }

    // Closing the window any other way (Esc, the close button) is Cancel.
    public FailureChoice Choice { get; private set; } = FailureChoice.Cancel;

    private void Retry_Click(object sender, RoutedEventArgs e) => Choose(FailureChoice.Retry);

    private void Skip_Click(object sender, RoutedEventArgs e) => Choose(FailureChoice.Skip);

    private void Choose(FailureChoice choice)
    {
        Choice = choice;
        DialogResult = true;
    }
}
