using HMS.Models;
using HMS.Services;
using Microsoft.Data.Sqlite;
using System.Data;

namespace HMS.Forms;

public class ReportsControl : ScaledUserControl
{
    private readonly AppUser currentUser;
    private readonly ReportsService service;

    private readonly DataGridView grid = new();
    private readonly ComboBox cmbReport = new();
    private readonly DateTimePicker dtpFrom = new();
    private readonly DateTimePicker dtpTo = new();
    private readonly Label lblRecordCount = UIComponents.CreateCountLabel("0 record(s)");
    private Label lblOverlay = null!;
    private Panel notificationBanner = null!;
    private Label lblNotification = null!;

    private readonly FlowLayoutPanel summaryPanel = new();

    private Button btnExportCsv = null!;
    private Button btnExportExcel = null!;
    private Button btnExportPdf = null!;

    private DataTable currentReport = new();
    private CancellationTokenSource? loadCts;

    public ReportsControl(AppUser? currentUser = null)
    {
        this.currentUser = AppSession.RequireAdministrator(currentUser);
        service = new ReportsService(this.currentUser);

        Dock = DockStyle.Fill;
        BackColor = UIHelper.Background;

        BuildInterface();
        _ = RefreshReportsAsync();
    }

    private void BuildInterface()
    {
        notificationBanner = UIComponents.CreateNotificationBanner(out lblNotification);

        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = UIHelper.Background
        };

        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Panel header = UIComponents.CreatePageHeader(
            "Reports & Analytics",
            "Review hospital operations, receivables aging, departmental/doctor revenue, cash reconciliation and lab turnaround."
        );

        summaryPanel.Dock = DockStyle.Fill;
        summaryPanel.FlowDirection = FlowDirection.LeftToRight;
        summaryPanel.WrapContents = false;
        summaryPanel.AutoScroll = true;
        summaryPanel.Padding = new Padding(2, 5, 2, 5);
        summaryPanel.BackColor = UIHelper.Background;

        Panel toolbar = BuildToolbar();

        Panel gridContainer = UIComponents.CreateGridContainer(grid, out lblOverlay, "Report data table");
        grid.AutoGenerateColumns = true;
        grid.DataBindingComplete += (_, _) => FormatNumericColumns();

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(summaryPanel, 0, 1);
        root.Controls.Add(toolbar, 0, 2);
        root.Controls.Add(gridContainer, 0, 3);

        Controls.Add(root);
        Controls.Add(notificationBanner);
    }

    private Panel BuildToolbar()
    {
        Panel toolbar = new()
        {
            Dock = DockStyle.Fill,
            BackColor = UIHelper.Background
        };

        FlowLayoutPanel filters = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0, 6, 0, 0)
        };

        ConfigureDatePicker(dtpFrom, "Start date", 0);
        ConfigureDatePicker(dtpTo, "End date", 1);

        dtpFrom.Value = DateTime.Today.AddDays(-29);
        dtpTo.Value = DateTime.Today;

        cmbReport.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbReport.Font = new Font("Segoe UI", 9.5f);
        cmbReport.Size = new Size(210, 34);
        cmbReport.AccessibleName = "Report type";
        cmbReport.TabIndex = 2;
        cmbReport.Margin = new Padding(4, 4, 8, 3);

        cmbReport.Items.AddRange(ReportTypes.All);
        cmbReport.SelectedIndex = 0;

        Label lblFrom = CreateFilterLabel("From");
        Label lblTo = CreateFilterLabel("To");
        Label lblType = CreateFilterLabel("Report");

        Button btnRefresh = UIComponents.CreateActionButton("Generate", UIHelper.Primary, 95, "Generate report", 3);
        btnExportCsv = UIComponents.CreateActionButton("Export CSV", Color.FromArgb(5, 150, 105), 105, "Export report to CSV", 4);
        btnExportExcel = UIComponents.CreateActionButton("Export Excel", Color.FromArgb(21, 128, 61), 115, "Export report to Excel", 5);
        btnExportPdf = UIComponents.CreateActionButton("Export PDF", Color.FromArgb(185, 28, 28), 105, "Export report to PDF", 6);

        btnRefresh.Click += async (_, _) => await RefreshReportsAsync();
        cmbReport.SelectedIndexChanged += async (_, _) => await RefreshReportsAsync();
        btnExportCsv.Click += (_, _) => ExportReport("csv");
        btnExportExcel.Click += (_, _) => ExportReport("xlsx");
        btnExportPdf.Click += (_, _) => ExportReport("pdf");

        filters.Controls.Add(lblFrom);
        filters.Controls.Add(dtpFrom);
        filters.Controls.Add(lblTo);
        filters.Controls.Add(dtpTo);
        filters.Controls.Add(lblType);
        filters.Controls.Add(cmbReport);
        filters.Controls.Add(btnRefresh);
        filters.Controls.Add(btnExportCsv);
        filters.Controls.Add(btnExportExcel);
        filters.Controls.Add(btnExportPdf);

        lblRecordCount.Dock = DockStyle.Right;
        lblRecordCount.Width = 115;
        lblRecordCount.TextAlign = ContentAlignment.MiddleCenter;

        toolbar.Controls.Add(filters);
        toolbar.Controls.Add(lblRecordCount);

        return toolbar;
    }

    private void FormatNumericColumns()
    {
        foreach (DataGridViewColumn column in grid.Columns)
        {
            if (column.ValueType == typeof(decimal))
            {
                column.DefaultCellStyle.Format = "N2";
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            else if (column.ValueType == typeof(double))
            {
                column.DefaultCellStyle.Format = "0.##";
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            else if (column.ValueType == typeof(long) &&
                     !column.HeaderText.EndsWith("ID", StringComparison.OrdinalIgnoreCase))
            {
                column.DefaultCellStyle.Format = "N0";
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    private async Task RefreshReportsAsync()
    {
        DateTime startDate = dtpFrom.Value.Date;
        DateTime endDate = dtpTo.Value.Date;

        if (startDate > endDate)
        {
            MessageBox.Show(
                "The starting date cannot be later than the ending date.",
                "Invalid Date Range",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
            return;
        }

        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();
        CancellationToken ct = loadCts.Token;

        UIComponents.SetLoadingState(lblOverlay, "Generating report...");
        SetExportButtonsEnabled(false);

        string reportType = cmbReport.SelectedItem?.ToString() ?? ReportTypes.Appointments;

        try
        {
            ReportSummary summary = await service.GetSummaryAsync(startDate, endDate, ct);
            DataTable table = await service.GetReportDataAsync(reportType, startDate, endDate, ct);

            if (ct.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            UpdateSummaryCards(summary);

            currentReport = table;
            grid.DataSource = null;
            grid.DataSource = currentReport;

            lblRecordCount.Text = $"{currentReport.Rows.Count} record(s)";
            SetExportButtonsEnabled(currentReport.Columns.Count > 0);
            UIComponents.UpdateEmptyState(
                grid,
                lblOverlay,
                "No records found for the selected report and date range."
            );
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is SqliteException or ArgumentException or UnauthorizedAccessException)
        {
            UIComponents.UpdateEmptyState(grid, lblOverlay, "Could not generate report.");
            ShowError($"Error loading report: {ex.Message}");
        }
    }

    private void SetExportButtonsEnabled(bool enabled)
    {
        btnExportCsv.Enabled = enabled;
        btnExportExcel.Enabled = enabled;
        btnExportPdf.Enabled = enabled;
    }

    private void UpdateSummaryCards(ReportSummary summary)
    {
        summaryPanel.Controls.Clear();

        summaryPanel.Controls.Add(CreateSummaryCard("Total Patients", summary.TotalPatients.ToString("N0")));
        summaryPanel.Controls.Add(CreateSummaryCard("Appointments", summary.AppointmentsInPeriod.ToString("N0")));
        summaryPanel.Controls.Add(CreateSummaryCard("Active Admissions", summary.ActiveAdmissions.ToString("N0")));
        summaryPanel.Controls.Add(CreateSummaryCard("Billed in Period", summary.BilledInPeriod.ToString("N2")));
        summaryPanel.Controls.Add(CreateSummaryCard("Collected in Period", summary.CollectedInPeriod.ToString("N2")));
        summaryPanel.Controls.Add(CreateSummaryCard("Outstanding Balance", summary.OutstandingBalance.ToString("N2")));
        summaryPanel.Controls.Add(CreateSummaryCard("Overdue (90+ Days)", summary.Overdue90PlusBalance.ToString("N2")));
        summaryPanel.Controls.Add(CreateSummaryCard(
            "Avg Lab Turnaround",
            summary.AverageLabTurnaroundHours.HasValue
                ? $"{summary.AverageLabTurnaroundHours.Value:0.##} hrs"
                : "N/A"
        ));
    }

    private static Panel CreateSummaryCard(string title, string value)
    {
        Panel card = new()
        {
            Size = new Size(155, 88),
            BackColor = UIHelper.White,
            Margin = new Padding(4, 2, 7, 2),
            Padding = new Padding(10),
            AccessibleName = $"{title}: {value}"
        };

        Label lblTitle = new()
        {
            Text = title,
            Location = new Point(10, 10),
            AutoSize = true,
            Font = new Font("Segoe UI", 9),
            ForeColor = UIHelper.TextMuted
        };

        Label lblValue = new()
        {
            Text = value,
            Location = new Point(10, 38),
            AutoSize = true,
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            ForeColor = UIHelper.TextDark
        };

        card.Controls.Add(lblTitle);
        card.Controls.Add(lblValue);

        card.Paint += (_, e) =>
        {
            using Pen pen = new(UIHelper.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        return card;
    }

    private void ExportReport(string format)
    {
        if (currentReport.Columns.Count == 0)
        {
            ShowError("There is no report data to export.");
            return;
        }

        string reportType = cmbReport.SelectedItem?.ToString() ?? "Report";
        string safeName = reportType.Replace(" ", "_").Replace("/", "_");

        (string filter, string ext) = format switch
        {
            "xlsx" => ("Excel Workbook (*.xlsx)|*.xlsx", "xlsx"),
            "pdf" => ("PDF Document (*.pdf)|*.pdf", "pdf"),
            _ => ("CSV files (*.csv)|*.csv", "csv")
        };

        using SaveFileDialog dialog = new()
        {
            Filter = filter,
            Title = $"Export {reportType}",
            FileName = $"{safeName}_{DateTime.Now:yyyyMMdd_HHmm}.{ext}"
        };

        Form? owner = FindForm();
        DialogResult result = owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        if (result != DialogResult.OK)
        {
            return;
        }

        try
        {
            switch (format)
            {
                case "xlsx":
                    ReportExporter.ExportToExcel(
                        currentReport, reportType, dtpFrom.Value.Date, dtpTo.Value.Date, dialog.FileName
                    );
                    break;
                case "pdf":
                    ReportExporter.ExportToPdf(
                        currentReport, reportType, dtpFrom.Value.Date, dtpTo.Value.Date, dialog.FileName
                    );
                    break;
                default:
                    ReportExporter.ExportToCsv(currentReport, dialog.FileName);
                    break;
            }

            UIComponents.ShowNotification(
                this,
                notificationBanner,
                lblNotification,
                $"Exported {reportType} to {Path.GetFileName(dialog.FileName)}."
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            ShowError($"Could not export the report: {ex.Message}");
        }
    }

    private static void ConfigureDatePicker(DateTimePicker picker, string accessibleName, int tabIndex)
    {
        picker.Format = DateTimePickerFormat.Custom;
        picker.CustomFormat = "dd MMM yyyy";
        picker.MinDate = new DateTime(1900, 1, 1);
        picker.MaxDate = DateTime.Today;
        picker.Size = new Size(125, 34);
        picker.Font = new Font("Segoe UI", 9.5f);
        picker.Margin = new Padding(3, 4, 8, 3);
        picker.AccessibleName = accessibleName;
        picker.TabIndex = tabIndex;
    }

    private static Label CreateFilterLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = UIHelper.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(6, 11, 2, 0)
        };
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Reports",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}
