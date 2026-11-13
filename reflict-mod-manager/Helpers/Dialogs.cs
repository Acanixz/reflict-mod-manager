using Avalonia.Controls;
using MessageBox.Avalonia.DTO;
using MessageBox.Avalonia.Enums;
using MessageBox.Avalonia.Models;
using MsBox.Avalonia;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Enums;
using System.Threading.Tasks;

namespace reflict_mod_manager.Helpers
{
    /// <summary>
    /// Builds the application's message boxes with a width cap.
    /// Prevents stretched-out dialogs or cropped text on smaller screens.
    /// </summary>
    public static class Dialogs
    {
        /// <summary>Widest a dialog gets before its message wraps.</summary>
        private const double MaxDialogWidth = 460;

        private const string CancelButtonText = "Cancel";

        /// <summary>Shows a message with a single OK button.</summary>
        public static Task ShowMessageAsync(string title, string message, Icon icon) =>
            MessageBoxManager.GetMessageBoxStandard(new MessageBoxStandardParams
            {
                ContentTitle = title,
                ContentMessage = message,
                ButtonDefinitions = ButtonEnum.Ok,
                Icon = icon,
                MaxWidth = MaxDialogWidth,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            }).ShowAsync();

        /// <summary>
        /// Asks the user to confirm an action, returning whether they did.
        /// <paramref name="confirmButtonText"/> labels the confirmation button; 
        /// Note: Cancel is the default action, so Enter doesn't auto-confirm.
        /// </summary>
        public static async Task<bool> ConfirmAsync(string title, string message, string confirmButtonText, Icon icon)
        {
            var answer = await MessageBoxManager.GetMessageBoxCustom(new MessageBoxCustomParams
            {
                ContentTitle = title,
                ContentMessage = message,
                Icon = icon,
                MaxWidth = MaxDialogWidth,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ButtonDefinitions =
                [
                    new ButtonDefinition { Name = confirmButtonText },
                    new ButtonDefinition { Name = CancelButtonText, IsDefault = true, IsCancel = true }
                ]
            }).ShowAsync();

            return answer == confirmButtonText;
        }
    }
}
