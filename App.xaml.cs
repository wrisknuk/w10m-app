using System;
using System.IO;
using Windows.ApplicationModel.Activation;
using Windows.Storage;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace StoreApp
{
    sealed partial class App : Application
    {
        public App()
        {
            try
            {
                InitializeComponent();
            }
            catch (Exception ex)
            {
                LogCrash("App ctor", ex);
                ShowError("App ctor", ex);
            }
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            try
            {
                Frame rootFrame = Window.Current.Content as Frame;
                if (rootFrame == null)
                {
                    rootFrame = new Frame();
                    Window.Current.Content = rootFrame;
                }

                if (rootFrame.Content == null)
                {
                    rootFrame.Navigate(typeof(MainPage), e.Arguments);
                }

                Window.Current.Activate();
            }
            catch (Exception ex)
            {
                LogCrash("OnLaunched", ex);
                ShowError("OnLaunched", ex);
            }
        }

        internal static void LogCrash(string where, Exception ex)
        {
            try
            {
                string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + where + "]\r\n"
                              + ex.ToString() + "\r\n\r\n";
                File.AppendAllText(
                    Path.Combine(ApplicationData.Current.LocalFolder.Path, "crash.log"),
                    text);
            }
            catch
            {
                // лог не должен ронять приложение
            }
        }

        private static void ShowError(string where, Exception ex)
        {
            try
            {
                var dialog = new MessageDialog(
                    "Ошибка при запуске (" + where + "):\n" + ex.Message + "\n\nПодробности — crash.log");
                var ignored = dialog.ShowAsync();
            }
            catch
            {
                // если и диалог не показывается — молчим
            }
        }
    }
}
