using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;

namespace TeamTrack.Infrastructure.Services;

public sealed class ReportExportService : IReportExportService
{
    private readonly IDashboardQueryService _queries;

    public ReportExportService(IDashboardQueryService queries) => _queries = queries;

    public async Task<byte[]> ExportCsvAsync(ReportFilterRequest filter, CancellationToken ct = default)
    {
        var rows = await _queries.GetReportRowsAsync(filter, ct);
        var sb = new StringBuilder();
        sb.AppendLine("WorkDate,EmployeeCode,EmployeeName,Team,FirstLoginUtc,LastLogoutUtc,LoggedInHours,ActiveHours,IdleHours,LockedHours,TopApplication");

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                r.WorkDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EscapeCsv(r.EmployeeCode),
                EscapeCsv(r.EmployeeName),
                EscapeCsv(r.TeamName),
                r.FirstLoginUtc?.ToString("O", CultureInfo.InvariantCulture) ?? "",
                r.LastLogoutUtc?.ToString("O", CultureInfo.InvariantCulture) ?? "",
                (r.TotalLoggedInSeconds / 3600.0).ToString("F2", CultureInfo.InvariantCulture),
                (r.TotalActiveSeconds / 3600.0).ToString("F2", CultureInfo.InvariantCulture),
                (r.TotalIdleSeconds / 3600.0).ToString("F2", CultureInfo.InvariantCulture),
                (r.TotalLockedSeconds / 3600.0).ToString("F2", CultureInfo.InvariantCulture),
                EscapeCsv(r.TopApplication ?? "")));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public async Task<byte[]> ExportExcelAsync(ReportFilterRequest filter, CancellationToken ct = default)
    {
        var rows = await _queries.GetReportRowsAsync(filter, ct);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Activity Report");

        var headers = new[]
        {
            "Work Date", "Employee Code", "Employee Name", "Team",
            "First Login (UTC)", "Last Logout (UTC)",
            "Logged-In Hours", "Active Hours", "Idle Hours", "Locked Hours", "Top Application"
        };

        for (var c = 0; c < headers.Length; c++)
        {
            var cell = sheet.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E293B");
            cell.Style.Font.FontColor = XLColor.White;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var rowIdx = i + 2;
            sheet.Cell(rowIdx, 1).Value = r.WorkDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            sheet.Cell(rowIdx, 2).Value = r.EmployeeCode;
            sheet.Cell(rowIdx, 3).Value = r.EmployeeName;
            sheet.Cell(rowIdx, 4).Value = r.TeamName;
            sheet.Cell(rowIdx, 5).Value = r.FirstLoginUtc?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "-";
            sheet.Cell(rowIdx, 6).Value = r.LastLogoutUtc?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "Active";
            sheet.Cell(rowIdx, 7).Value = Math.Round(r.TotalLoggedInSeconds / 3600.0, 2);
            sheet.Cell(rowIdx, 8).Value = Math.Round(r.TotalActiveSeconds / 3600.0, 2);
            sheet.Cell(rowIdx, 9).Value = Math.Round(r.TotalIdleSeconds / 3600.0, 2);
            sheet.Cell(rowIdx, 10).Value = Math.Round(r.TotalLockedSeconds / 3600.0, 2);
            sheet.Cell(rowIdx, 11).Value = r.TopApplication ?? "-";
        }

        sheet.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }
}
