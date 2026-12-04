using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using AvaloniaFingerprint.Services;
using AvaloniaFingerprint.ViewModels;
using AvaloniaFingerprint.Views;

namespace AvaloniaFingerprint;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = AppServices.Current;
            desktop.ShutdownRequested += (_, _) => services.Dispose();
            services.Theme.Load();
            services.Theme.Apply();
            services.Fingerprint.Start();
            services.Camera.Start();

            // Tidak ada login interaktif: identitas petugas diisi AppServices dari
            // FingerSettings:CurrentUsername, sehingga aplikasi langsung membuka MainWindow
            // dengan halaman awal Verifikasi Sidik Jari.
            var mainViewModel = new MainWindowViewModel(services);
            desktop.MainWindow = new MainWindow { DataContext = mainViewModel };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
