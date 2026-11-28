using System.Windows;

namespace AviationWeatherTool.Views;

public enum ThemedDialogButtons
{
    Ok,
    YesNo
}

public enum ThemedDialogTone
{
    Information,
    Warning,
    Error
}

public partial class ThemedDialogWindow : Window
{
    public ThemedDialogWindow(
        string title,
        string message,
        ThemedDialogButtons buttons,
        ThemedDialogTone tone)
    {
        InitializeComponent();
        Title = title;
        DialogTitle.Text = title;
        DialogMessage.Text = message;

        if (buttons == ThemedDialogButtons.Ok)
        {
            BtnYes.Content = "OK";
            BtnYes.IsDefault = true;
            BtnNo.Visibility = Visibility.Collapsed;
        }

        switch (tone)
        {
            case ThemedDialogTone.Warning:
                ToneIcon.Text = "!";
                ToneIcon.Foreground = (System.Windows.Media.Brush)FindResource("WarningForeground");
                break;
            case ThemedDialogTone.Error:
                ToneIcon.Text = "X";
                ToneIcon.Foreground = (System.Windows.Media.Brush)FindResource("TopBarExitForeground");
                break;
        }
    }

    public static bool Show(
        Window? owner,
        string title,
        string message,
        ThemedDialogButtons buttons = ThemedDialogButtons.Ok,
        ThemedDialogTone tone = ThemedDialogTone.Information)
    {
        var dialog = new ThemedDialogWindow(title, message, buttons, tone);
        if (owner != null)
        {
            dialog.Owner = owner;
        }

        return dialog.ShowDialog() == true;
    }

    private void BtnYes_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void BtnNo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
