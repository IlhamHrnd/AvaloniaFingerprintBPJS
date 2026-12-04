using AvaloniaFingerprint.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Diagnostics;
using System.Drawing.Printing;
using Telerik.Reporting;
using Telerik.Reporting.Drawing;
using Telerik.Reporting.Processing;

namespace AvaloniaFingerprint.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    protected void printProcess(Filters.Printout.Print print)
    {
        if (string.IsNullOrEmpty(print.printerName)) return;
        else if (print.rptSource.Count == 0) return;

        try
        {
            var rbs = new ReportBook();
            foreach (var item in print.rptSource)
            {
                rbs.ReportSources.Add(item);
            }

            var irs = new InstanceReportSource
            {
                ReportDocument = rbs
            };

            foreach (var item in print.parameters)
            {
                irs.Parameters.Add(new Telerik.Reporting.Parameter(item.name, item.value));
            }

            var printCopies = print.copies <= 0 ? (short)1 : (print.copies > short.MaxValue ? short.MaxValue : (short)print.copies);
            var ps = new PrinterSettings
            {
                PrinterName = print.printerName,
                FromPage = print.fromPage,
                ToPage = print.toPage,
                Copies = printCopies
            };

            // Label PrinterLaser memakai stok label 50 x 30 mm. Nama printer dibaca dari kunci
            // konfigurasi yang sama dengan yang dipakai ViewModel saat mengisi print.printerName,
            // sehingga printer lain (PrinterNormal, dst.) tetap memakai ukuran halaman laporannya.
            var laserPrinter = AppServices.Current.Settings.Configuration["Apps:PrinterLaser"] ?? string.Empty;
            var useLabelPaperSize = laserPrinter.Length > 0
                && string.Equals(print.printerName, laserPrinter, StringComparison.OrdinalIgnoreCase);

            if (ps.IsValid)
            {
                foreach (var reportSource in rbs.ReportSources)
                {
                    if (reportSource is not InstanceReportSource instance) continue;
                    if (instance.ReportDocument is not Telerik.Reporting.Report report) continue;

                    var reportPage = report.PageSettings;

                    if (useLabelPaperSize)
                    {
                        // 50 x 30 mm (setara 196,85 x 118,11 hundredths of an inch pada GDI PaperSize).
                        reportPage.PaperKind = PaperKind.Custom;
                        reportPage.PaperSize = new SizeU(Unit.Mm(50), Unit.Mm(30));
                        useLabelLayout(report);
                    }

                    var paperWidth = reportPage.PaperSize.Width.ChangeType(UnitType.Inch).Value;
                    var paperHeight = reportPage.PaperSize.Height.ChangeType(UnitType.Inch).Value;
                    var contentWidth = report.Width.ChangeType(UnitType.Inch).Value;

                    var contentHeight = 0.0;
                    foreach (var reportItem in report.Items)
                    {
                        if (reportItem is Telerik.Reporting.ReportSection section)
                            contentHeight += section.Height.ChangeType(UnitType.Inch).Value;
                    }

                    // Laporan berhalaman banyak / lebih lebar dari kertas: biarkan margin desain apa adanya.
                    if (contentWidth > paperWidth || contentHeight > paperHeight) continue;

                    var marginX = toMargin((paperWidth - contentWidth) / 2.0);
                    var marginY = toMargin((paperHeight - contentHeight) / 2.0);

                    reportPage.Margins = new MarginsU(
                        Unit.Inch(marginX), // Left
                        Unit.Inch(marginX), // Right
                        Unit.Inch(marginY), // Top
                        Unit.Inch(marginY)  // Bottom
                    );
                }
            }

            var spc = new StandardPrintController();
            var rp = new ReportProcessor
            {
                PrintController = spc
            };

            rp.PrintReport(irs, ps);
        }
        catch (Exception e)
        {
            // Cetak e.ToString() (bukan hanya Message) supaya InnerException ikut tercatat:
            // kegagalan dependency/report sering terbungkus TypeInitializationException.
            Trace.WriteLine($"[Printout] Gagal mencetak '{print.printerName}': {e}");
        }

        return;
    }

    private double toMargin(double available)
    {
        const double targetMarginInch = 20 / 100.0;
        var value = Math.Min(targetMarginInch, available);
        return value <= 0.0 ? 0.0 : Math.Floor(value * 1000.0) / 1000.0;
    }

    /// <summary>
    /// Tata letak ringkas label pasien (laporan Barcode) untuk stok label 50 x 30 mm milik
    /// PrinterLaser. Laporan Barcode didesain untuk kertas 83 x 30 mm, sehingga pada halaman
    /// 50 mm isinya akan terpotong bila ukuran item dibiarkan. Hanya nama/ukuran/posisi/font
    /// yang diperkecil; parameter, format, dan nilai data tidak diubah. Laporan lain dan
    /// printer lain tidak melewati jalur ini sehingga tata letaknya tetap seperti semula.
    /// </summary>
    private static void useLabelLayout(Telerik.Reporting.Report report)
    {
        if (!string.Equals(report.Name, "Barcode", StringComparison.OrdinalIgnoreCase)) return;

        report.Width = Unit.Inch(1.78);

        foreach (var item in report.Items)
        {
            if (item is not Telerik.Reporting.ReportSection section) continue;

            section.Height = Unit.Inch(0.9);

            foreach (var reportItem in section.Items)
            {
                if (reportItem is not Telerik.Reporting.ReportItem labelItem) continue;

                var (x, y, width, height, fontSize) = labelItem.Name switch
                {
                    "textBox6" => (0.02, 0.00, 1.72, 0.14, 7.5),   // nama pasien
                    "textBox7" => (0.02, 0.15, 0.78, 0.13, 6.5),   // usia
                    "textBox2" => (0.82, 0.15, 0.92, 0.13, 6.5),   // jenis kelamin
                    "textBox1" => (0.02, 0.29, 0.56, 0.13, 6.5),   // judul "Tgl Lahir"
                    "textBox8" => (0.60, 0.29, 0.66, 0.13, 6.5),   // tanggal lahir
                    "textBox5" => (0.02, 0.43, 1.72, 0.14, 6.5),   // RM / no. registrasi
                    "barcode1" => (0.02, 0.59, 1.12, 0.30, 0.0),   // barcode RM
                    "textBox3" => (1.18, 0.59, 0.56, 0.30, 15.0),  // no. antrian
                    _ => (0.0, 0.0, 0.0, 0.0, 0.0)
                };

                if (width <= 0.0) continue;

                labelItem.Location = new PointU(Unit.Inch(x), Unit.Inch(y));
                labelItem.Size = new SizeU(Unit.Inch(width), Unit.Inch(height));
                if (fontSize > 0.0) labelItem.Style.Font.Size = Unit.Point(fontSize);
            }
        }
    }
}
