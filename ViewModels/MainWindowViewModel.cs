using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Threading;
using AvaloniaFingerprint.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AvaloniaFingerprint.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly AppServices _services;

    public MainWindowViewModel(AppServices services)
    {
        _services = services;

        Verifikasi = new VerifikasiViewModel(services);
        KodeBooking = new KodeBookingViewModel(services);
        RujukanBaru = new RujukanBaruViewModel(services);

        var assembly = typeof(MainWindowViewModel).Assembly;
        ApplicationVersion = assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        BuildTimestamp = File.Exists(assembly.Location)
            ? File.GetLastWriteTime(assembly.Location).ToString("yyyy-MM-dd HH:mm")
            : DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        services.Fingerprint.DeviceStateChanged += OnDeviceStateChanged;
        services.Camera.DeviceStatusChanged += OnCameraStatusChanged;

        Verifikasi.CameraUsageChanged += OnVerifikasiCameraUsageChanged;

        CurrentPage = Verifikasi;

        Trace.WriteLine($"[MainWindowViewModel] Initialized. ReaderState={_services.Fingerprint.DeviceState.State}, IsDeviceConnected={_services.Fingerprint.IsDeviceConnected}, DeviceName={_services.Fingerprint.DeviceName}");
        Trace.WriteLine($"[MainWindowViewModel] Initialized. IsCameraConnected={_services.Camera.IsDeviceConnected}, CameraName={_services.Camera.DeviceName}");

        UpdateDeviceState();
        UpdateCameraState();
    }

    public VerifikasiViewModel Verifikasi { get; }
    public KodeBookingViewModel KodeBooking { get; }
    public RujukanBaruViewModel RujukanBaru { get; }

    /// <summary>Dipasang oleh MainWindow untuk membuka dialog Pengaturan Tema (§9.7).</summary>
    public Func<Task>? ShowThemeDialog { get; set; }

    // ===== Navigasi sidebar: halaman aktif + judul header (§8.1, §8.3) =====
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle))]
    [NotifyPropertyChangedFor(nameof(PageSubtitle))]
    [NotifyPropertyChangedFor(nameof(IsVerifikasiSelected))]
    [NotifyPropertyChangedFor(nameof(IsKodeBookingSelected))]
    [NotifyPropertyChangedFor(nameof(IsRujukanBaruSelected))]
    [NotifyPropertyChangedFor(nameof(IsPageHeaderVisible))]
    private ViewModelBase? _currentPage;

    public string PageTitle => CurrentPage switch
    {
        RujukanBaruViewModel => "Rujukan Baru",
        KodeBookingViewModel => "Kode Booking",
        _ => "Verifikasi Sidik Jari"
    };

    public string PageSubtitle => CurrentPage switch
    {
        RujukanBaruViewModel => "Registrasi pasien rujukan dan cetak label registrasi",
        KodeBookingViewModel => "Cetak SEP & barcode kode booking",
        _ => "Verifikasi peserta melalui sidik jari atau wajah"
    };

    public bool IsVerifikasiSelected => ReferenceEquals(CurrentPage, Verifikasi);

    public bool IsKodeBookingSelected => ReferenceEquals(CurrentPage, KodeBooking);

    public bool IsRujukanBaruSelected => ReferenceEquals(CurrentPage, RujukanBaru);

    /// <summary>
    /// Halaman Rujukan Baru membawa header navy sendiri (§8.7), jadi header putih shell
    /// disembunyikan hanya untuk halaman itu. Dua halaman lain tetap memakai header shell
    /// seperti sebelumnya.
    /// </summary>
    public bool IsPageHeaderVisible => CurrentPage is not RujukanBaruViewModel;

    [RelayCommand]
    private void ShowVerifikasiPage() => CurrentPage = Verifikasi;

    [RelayCommand]
    private void ShowKodeBookingPage() => CurrentPage = KodeBooking;

    [RelayCommand]
    private void ShowRujukanBaruPage() => CurrentPage = RujukanBaru;

    // ===== Info versi (footer sidebar & status bar, §8.2/§8.4) =====
    public string ApplicationVersion { get; }

    public string BuildTimestamp { get; }

    public string VersionInfo => $"v{ApplicationVersion} · build {BuildTimestamp}";

    [RelayCommand]
    private Task OpenThemeDialogAsync() => ShowThemeDialog?.Invoke() ?? Task.CompletedTask;

    [ObservableProperty] private bool _deviceConnected;

    [ObservableProperty] private string _deviceStatus = FingerprintServices.SearchingStatus;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeviceTooltip))]
    private string _deviceDetail = string.Empty;

    [ObservableProperty] private bool _cameraConnected;
    [ObservableProperty] private string _cameraStatus = CameraServices.SearchingStatus;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CameraTooltip))]
    private string _cameraDetail = string.Empty;

    private bool _previewStarting;

    public string DeviceTooltip => $"Fingerprint: {DeviceDetail}";

    public string CameraTooltip => $"Kamera: {CameraDetail}";

    private void OnDeviceStateChanged(object? sender, FingerprintDeviceState state) =>
        Dispatcher.UIThread.Post(UpdateDeviceState);

    private void OnCameraStatusChanged(object? sender, DeviceStatusEventArgs e) =>
        Dispatcher.UIThread.Post(UpdateCameraState);

    private void OnVerifikasiCameraUsageChanged() =>
        Dispatcher.UIThread.Post(async () =>
        {
            if (!Verifikasi.IsWajahMode && _services.Camera.IsConnected)
            {
                try
                {
                    await _services.Camera.StopPreviewAsync();
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"[MainWindowViewModel] Camera preview stop failed: {ex.GetType().Name}: {ex.Message}");
                }
            }

            UpdateCameraState();
        });

    private void UpdateCameraState()
    {
        var isStreaming = _services.Camera.IsConnected;
        var cameraName = _services.Camera.DeviceName;

        Trace.WriteLine($"[MainWindowViewModel] UpdateCameraState. Streaming={isStreaming}, State={_services.Camera.StreamState}, Name={cameraName}");

        CameraConnected = _services.Camera.IsDeviceConnected;
        CameraStatus = _services.Camera.ResolveStatus();

        var detail = _services.Camera.ResolveDetail();
        CameraDetail = detail;

        Verifikasi.OnCameraStatusChanged(isStreaming, CameraStatus, detail);

        _ = EnsureCameraPreviewAsync();
    }

    private async Task EnsureCameraPreviewAsync()
    {
        if (_previewStarting || _services.Camera.IsConnected)
            return;

        if (!_services.Camera.IsDeviceConnected)
            return;

        if (!Verifikasi.IsWajahMode)
            return;

        _previewStarting = true;
        try
        {
            await _services.Camera.StartPreviewAsync();
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[MainWindowViewModel] Camera preview start failed: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _previewStarting = false;
        }
    }

    private void UpdateDeviceState()
    {
        var fingerprint = _services.Fingerprint;
        var state = fingerprint.DeviceState;

        Trace.WriteLine($"[MainWindowViewModel] UpdateDeviceState. State={state.State}, Connected={fingerprint.IsDeviceConnected}, Name={state.DeviceName ?? "-"}, Detail={state.Detail ?? "-"}");

        DeviceConnected = fingerprint.IsDeviceConnected;

        DeviceStatus = fingerprint.ResolveStatus();
        DeviceDetail = fingerprint.ResolveDetail();

        Verifikasi.OnDeviceStatusChanged(DeviceConnected);
    }
}

