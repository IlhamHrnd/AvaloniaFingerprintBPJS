using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.Configuration;

namespace AvaloniaFingerprint.Services;

public sealed class AppServices : IDisposable
{
    private static AppServices? _current;

    public static AppServices Current => _current ??= new AppServices();

    private AppServices()
    {
        Settings = AppSettings.Load();
        Theme = new ThemeService();

        PurgeLegacyBiometricStore(Settings.Configuration);

        // Identitas petugas berasal dari konfigurasi (FingerSettings:CurrentUsername). Nilai yang
        // sama dipakai setiap service sebagai header Authorization Bearer dan sebagai userId pada
        // Create Registration (lihat BaseService.currentUsername). Bila kosong, aplikasi tetap
        // berjalan; request BPJS dikirim tanpa header Authorization dan galat ditangani lewat
        // pesan service yang sudah ada, bukan lewat UI login.
        var currentUsername = Settings.Configuration["FingerSettings:CurrentUsername"]?.Trim();
        if (string.IsNullOrEmpty(currentUsername))
            Trace.WriteLine("[AppServices] FingerSettings:CurrentUsername kosong. Request BPJS dikirim tanpa header Authorization.");

        Fingerprint = new FingerprintServices(Settings.Configuration);
        Camera = new CameraServices(Settings.Configuration);
        Appointment = new AppointmentServices(Settings.Configuration);
        Patient = new PatientServices(Settings.Configuration);
        Rujukan = new RujukanServices(Settings.Configuration);
        Registration = new RegistrationServices(Settings.Configuration);
        ServiceUnit = new ServiceUnitServices(Settings.Configuration);
        Paramedic = new ParamedicServices(Settings.Configuration);
        Printout = new PrintoutServices(Settings.Configuration);

        FaceRecognition = new FaceRecognitionService(Settings.Configuration);
    }

    private static void PurgeLegacyBiometricStore(IConfiguration config)
    {
        try
        {
            var name = config["Storage:RegistrationsFile"] ?? "registrations.json";
            var path = Path.IsPathRooted(name) ? name : Path.Combine(AppContext.BaseDirectory, name);
            if (!File.Exists(path))
                return;

            File.Delete(path);
            Trace.WriteLine($"[AppServices] Legacy biometric store removed: {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[AppServices] Legacy biometric store removal failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public AppSettings Settings { get; }
    public ThemeService Theme { get; }
    public FingerprintServices Fingerprint { get; }
    public CameraServices Camera { get; }
    public AppointmentServices Appointment { get; }
    public PatientServices Patient { get; }
    public RujukanServices Rujukan { get; }
    public RegistrationServices Registration { get; }
    public ServiceUnitServices ServiceUnit { get; }
    public ParamedicServices Paramedic { get; }
    public PrintoutServices Printout { get; }
    public FaceRecognitionService FaceRecognition { get; }

    public void Dispose()
    {
        Fingerprint.Dispose();
        Camera.Dispose();
        FaceRecognition.Dispose();
        _current = null;
    }
}
