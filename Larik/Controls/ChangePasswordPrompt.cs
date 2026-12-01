using Larik.Data;
using Larik.Services;
using Larik.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Larik.Controls;

/// <summary>
/// Prompts for a replacement password when a provider reports that the login's password expired or
/// must be changed at sign-in. Policy errors stay inside the dialog so the user can adjust the new
/// password without restarting the connect flow.
/// </summary>
internal static class ChangePasswordPrompt
{
    public static async Task<bool> ShowAsync(
        XamlRoot xamlRoot,
        StudioViewModel.PasswordChangePromptContext context)
    {
        var theme = xamlRoot.Content is FrameworkElement element
            ? element.ActualTheme
            : ElementTheme.Default;
        var mutedBrush = ThemeService.GetBrush("StudioTextMutedBrush", theme, StudioColors.Muted);
        var dangerBrush = ThemeService.GetBrush("StudioDangerBrush", theme, StudioColors.Danger);

        var identity = context.Space.Connection.Identity;
        var leadText = context.FailureKind == ConnectionFailureKind.PasswordMustChange
            ? string.IsNullOrWhiteSpace(identity)
                ? "The server requires a new password before signing in."
                : $"The server requires a new password for {identity} before signing in."
            : string.IsNullOrWhiteSpace(identity)
                ? "The password for this account has expired. Choose a new password to connect."
                : $"The password for {identity} has expired. Choose a new password to connect.";

        var newPasswordBox = new PasswordBox
        {
            PlaceholderText = "Enter new password",
            PasswordRevealMode = PasswordRevealMode.Peek,
        };
        AutomationProperties.SetName(newPasswordBox, "New password");

        var confirmPasswordBox = new PasswordBox
        {
            PlaceholderText = "Re-enter new password",
            PasswordRevealMode = PasswordRevealMode.Peek,
        };
        AutomationProperties.SetName(confirmPasswordBox, "Confirm new password");

        var status = new TextBlock
        {
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Foreground = dangerBrush,
            Visibility = Visibility.Collapsed,
        };
        // Do not override AutomationProperties.Name: WinUI exposes TextBlock.Text as its UIA Name,
        // so leaving it unset lets screen readers and UI tests read the actual validation or server message.
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Assertive);

        var body = new StackPanel { MinWidth = 340, Spacing = 12 };
        body.Children.Add(new TextBlock
        {
            Text = leadText,
            TextWrapping = TextWrapping.Wrap,
        });

        var endpoint = context.Space.Connection.Endpoint;
        if (!string.IsNullOrWhiteSpace(endpoint))
        {
            body.Children.Add(new TextBlock
            {
                Text = endpoint,
                FontSize = 11,
                Foreground = mutedBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, -6, 0, 0),
            });
        }

        var newGroup = new StackPanel { Spacing = 4 };
        newGroup.Children.Add(new TextBlock { Text = "New password", FontSize = 11 });
        newGroup.Children.Add(newPasswordBox);
        body.Children.Add(newGroup);

        var confirmGroup = new StackPanel { Spacing = 4 };
        confirmGroup.Children.Add(new TextBlock { Text = "Confirm new password", FontSize = 11 });
        confirmGroup.Children.Add(confirmPasswordBox);
        body.Children.Add(confirmGroup);

        body.Children.Add(status);

        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = "Change password",
            Content = body,
            PrimaryButtonText = "Update & connect",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };

        void ShowStatus(string message, Microsoft.UI.Xaml.Media.Brush brush)
        {
            status.Text = message;
            status.Foreground = brush;
            status.Visibility = Visibility.Visible;
        }

        dialog.Opened += (_, _) => newPasswordBox.Focus(FocusState.Programmatic);

        var changed = false;
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var newPassword = newPasswordBox.Password;
            var confirmPassword = confirmPasswordBox.Password;

            if (string.IsNullOrEmpty(newPassword))
            {
                args.Cancel = true;
                ShowStatus("Enter a new password.", dangerBrush);
                newPasswordBox.Focus(FocusState.Programmatic);
                return;
            }

            if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
            {
                args.Cancel = true;
                ShowStatus("Passwords do not match.", dangerBrush);
                confirmPasswordBox.Focus(FocusState.Programmatic);
                confirmPasswordBox.SelectAll();
                return;
            }

            var deferral = args.GetDeferral();
            newPasswordBox.IsEnabled = false;
            confirmPasswordBox.IsEnabled = false;
            dialog.IsPrimaryButtonEnabled = false;
            ShowStatus("Updating password…", mutedBrush);

            try
            {
                await context.ChangePasswordAsync(newPassword, CancellationToken.None);
                changed = true;
            }
            catch (Exception ex)
            {
                args.Cancel = true;
                ShowStatus(ex.Message, dangerBrush);
                newPasswordBox.IsEnabled = true;
                confirmPasswordBox.IsEnabled = true;
                dialog.IsPrimaryButtonEnabled = true;
                newPasswordBox.Focus(FocusState.Programmatic);
                newPasswordBox.SelectAll();
            }
            finally
            {
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();
        return changed;
    }
}
