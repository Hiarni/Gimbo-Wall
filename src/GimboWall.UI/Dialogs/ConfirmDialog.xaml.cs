using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GimboWall.Common.I18n;
using GimboWall.UI.Converters;
using GimboWall.UI.Services;

namespace GimboWall.UI.Dialogs;

public enum ConfirmIconType
{
    Default,
    Trash,
    Warning,
    Check,
    Info
}

public partial class ConfirmDialog : Window
{
    private static readonly PathToIconConverter IconConv = new();

    public ConfirmDialog(string appName, string appPath)
    {
        InitializeComponent();
        GimboWallWindowChrome.Apply(this, 12);
        Icon = AppIconHelper.CreateShieldImageSource(64);
        Title = Strings.T("WindowConfirm");

        AppTitleLbl.Text = string.IsNullOrWhiteSpace(appName) ? System.IO.Path.GetFileNameWithoutExtension(appPath) : appName;
        MessageLbl.Text = Strings.T("RemoveRuleConfirm");
        OkBtn.Content = Strings.T("CleanupRemove");
        CancelBtn.Content = Strings.T("Cancel");
        ApplyTone(ConfirmIconType.Trash);

        var icon = IconConv.Convert(appPath, typeof(ImageSource), null!, null!) as ImageSource;
        if (icon != null)
        {
            AppIconImg.Source = icon;
            AppIconImg.Visibility = Visibility.Visible;
            TrashPath.Visibility = Visibility.Collapsed;
            AlertPath.Visibility = Visibility.Collapsed;
            CheckPath.Visibility = Visibility.Collapsed;
        }
        else
        {
            AppIconImg.Visibility = Visibility.Collapsed;
            TrashPath.Visibility = Visibility.Visible;
            AlertPath.Visibility = Visibility.Collapsed;
            CheckPath.Visibility = Visibility.Collapsed;
        }
    }

    public ConfirmDialog(string title, string message, string okText = "", string? cancelText = null, ConfirmIconType iconType = ConfirmIconType.Default)
    {
        InitializeComponent();
        GimboWallWindowChrome.Apply(this, 12);
        Icon = AppIconHelper.CreateShieldImageSource(64);
        Title = Strings.T("WindowConfirm");

        AppTitleLbl.Text = title;
        MessageLbl.Text = message;
        OkBtn.Content = string.IsNullOrWhiteSpace(okText) ? Strings.T("Ok") : okText;

        if (string.IsNullOrWhiteSpace(cancelText))
        {
            CancelBtn.Visibility = Visibility.Collapsed;
            OkBtn.IsCancel = true; // Esc works only through a visible button
        }
        else
        {
            CancelBtn.Content = cancelText;
            CancelBtn.Visibility = Visibility.Visible;
        }

        AppIconImg.Visibility = Visibility.Collapsed;
        TrashPath.Visibility = Visibility.Collapsed;
        AlertPath.Visibility = Visibility.Collapsed;
        CheckPath.Visibility = Visibility.Collapsed;

        if (iconType == ConfirmIconType.Check) CheckPath.Visibility = Visibility.Visible;
        else if (iconType == ConfirmIconType.Trash) TrashPath.Visibility = Visibility.Visible;
        else AlertPath.Visibility = Visibility.Visible;
        ApplyTone(iconType);
    }

    /// <summary>The head takes the dialog's colour; deleting gets a red button like "Block", so it never looks like a plain OK.</summary>
    private void ApplyTone(ConfirmIconType iconType)
    {
        HeadTint.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, iconType switch
        {
            ConfirmIconType.Trash => "BadgeBlockFgBrush",
            ConfirmIconType.Check => "BadgeAllowFgBrush",
            ConfirmIconType.Info => "AccentBrush",
            _ => "BadgeWarnFgBrush"
        });
        if (iconType == ConfirmIconType.Trash) OkBtn.Style = (Style)FindResource("PopupDangerButton");
    }

    public static bool Show(Window? owner, string title, string message, string okText, string? cancelText = null, ConfirmIconType iconType = ConfirmIconType.Default)
    {
        var dlg = new ConfirmDialog(title, message, okText, cancelText, iconType);
        if (owner != null) dlg.Owner = owner;
        return dlg.ShowDialog() == true;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    /// <summary>Set for an allow: OK is refused while a window of another program lies over the dialog.</summary>
    public bool RefuseWhenCovered { get; set; }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (RefuseWhenCovered && PopupWindowHelper.RefuseWhenCovered(this)) return;
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
