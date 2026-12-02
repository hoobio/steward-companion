using Windows.System;

namespace Steward.App.Services;

public static class WindowsShell
{
    private static readonly string RealDataRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Steward");

    public static string DisplayDataFolder(string realDataFolder)
    {
        if (!AppInfo.IsPackaged)
        {
            return realDataFolder;
        }

        var relative = Path.GetRelativePath(RealDataRoot, realDataFolder);
        var virtualised = Path.Combine(Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path, "Local", "Steward", relative);
        return Directory.Exists(virtualised) ? virtualised : realDataFolder;
    }

    public static string? ProtocolActivationUri() =>
        AppInfo.IsPackaged && Windows.ApplicationModel.AppInstance.GetActivatedEventArgs() is Windows.ApplicationModel.Activation.IProtocolActivatedEventArgs protocol
            ? protocol.Uri.AbsoluteUri
            : null;

    public static bool ShowNotification(string title, string body)
    {
        if (!AppInfo.IsPackaged)
        {
            return false;
        }

        try
        {
            var xml = Windows.UI.Notifications.ToastNotificationManager.GetTemplateContent(Windows.UI.Notifications.ToastTemplateType.ToastText02);
            var texts = xml.GetElementsByTagName("text");
            texts[0].AppendChild(xml.CreateTextNode(title));
            texts[1].AppendChild(xml.CreateTextNode(body));
            Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier().Show(new Windows.UI.Notifications.ToastNotification(xml));
            return true;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static async Task LaunchUriAsync(Uri uri) => await Launcher.LaunchUriAsync(uri);

    public static async Task LaunchWithAppPickerAsync(Uri uri, nint ownerWindow)
    {
        var options = new LauncherOptions { DisplayApplicationPicker = true };
        WinRT.Interop.InitializeWithWindow.Initialize(options, ownerWindow);
        await Launcher.LaunchUriAsync(uri, options);
    }
}
