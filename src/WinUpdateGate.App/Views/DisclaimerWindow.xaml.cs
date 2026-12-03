using System.IO;
using System.Windows;
using WinUpdateGate.Services;

namespace WinUpdateGate.Views;
public partial class DisclaimerWindow : Window
{
    public DisclaimerWindow()
    {
        InitializeComponent();
    }

    void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (Acknowledgement.IsChecked != true)
            return;
        try
        {
            (Preferences.Load()with
            {
                AcceptedDisclaimerVersion = Preferences.CurrentDisclaimerVersion
            }

            ).Save();
            DialogResult = true;
        }
        catch (Exception ex)when (ex is IOException or UnauthorizedAccessException)
        {
            SaveError.Text = "Could not save your acknowledgement: " + ex.Message;
        }
    }
}
