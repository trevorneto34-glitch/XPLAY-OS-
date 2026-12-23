using System;
using System.Diagnostics;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace XPLAY_OS
{
    sealed partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            Suspending += OnSuspending;
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            // Diagnostic-only native bridge probe. It does not change the XPLAY OS UI.
            try
            {
                Debug.WriteLine(RuntimeBridge.GetDiagnostic());
            }
            catch (Exception ex)
            {
                Debug.WriteLine("XPLAY OS native runtime bridge unavailable: " + ex.Message);
            }

            Frame rootFrame = Window.Current.Content as Frame;

            if (rootFrame == null)
            {
                rootFrame = new Frame();
                rootFrame.NavigationFailed += OnNavigationFailed;
                Window.Current.Content = rootFrame;
            }

            if (rootFrame.Content == null)
            {
                rootFrame.Navigate(typeof(MainPage), e.Arguments);
            }

            Window.Current.Activate();
        }

        private void OnNavigationFailed(
            object sender,
            Windows.UI.Xaml.Navigation.NavigationFailedEventArgs e)
        {
            throw new Exception(
                "Falha ao abrir: " + e.SourcePageType.FullName);
        }

        private void OnSuspending(
            object sender,
            SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            deferral.Complete();
        }
    }
}
