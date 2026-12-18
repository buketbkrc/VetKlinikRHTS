using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;
using VetKlinikRHTS.Services;

namespace VetKlinikRHTS.Controllers
{
    [Authorize(Roles = "Admin,Veteriner")]
    public class ReportsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly VaccineService _vaccineService;

        public ReportsController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager,
            VaccineService vaccineService)
        {
            _context = context;
            _userManager = userManager;
            _vaccineService = vaccineService;
        }

        public async Task<IActionResult> Index(DateTime? from, DateTime? to)
        {
            var (start, end) = GetRange(from, to);
            var rows = await GetVetRowsAsync(start, end);

            var dueVac = await GetDueVaccinationsAsync();

            return View(new ReportViewModel
            {
                FromDate = start,
                ToDate = end,
                TotalAppointments = rows.Sum(x => x.TotalCount),
                CompletedAppointments = rows.Sum(x => x.CompletedCount),
                CancelledAppointments = rows.Sum(x => x.CancelledCount),
                TotalRevenue = rows.Sum(x => x.Revenue),
                VetSummaries = rows,
                DueVaccinations = dueVac
            });
        }

        public async Task<IActionResult> ExportAppointmentsCsv(DateTime? from, DateTime? to)
        {
            var (start, end) = GetRange(from, to);
            var rows = await GetVetRowsAsync(start, end);

            var sb = new StringBuilder("Hekim;Klinik;Toplam;Tamamlanan;İptal;Gelir\n");
            foreach (var r in rows)
            {
                sb.AppendLine($"{Csv(r.VeterinarianName)};{Csv(r.ClinicName)};{r.TotalCount};{r.CompletedCount};{r.CancelledCount};{r.Revenue.ToString("0.00", CultureInfo.InvariantCulture)}");
            }

            return File(new UTF8Encoding(true).GetBytes(sb.ToString()), "text/csv; charset=utf-8", $"randevu-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
        }

        public async Task<IActionResult> ExportVaccinationsCsv()
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var list = await GetDueVaccinationsAsync();

            var sb = new StringBuilder("Aşı;Hasta;Sahibi;Tarih;Durum\n");
            foreach (var v in list)
            {
                var durum = v.NextDueDate!.Value < today ? "Gecikmiş" : "Yaklaşan";
                sb.AppendLine($"{Csv(v.VaccineName)};{Csv(v.Pet?.Name)};{Csv(v.Pet?.Owner?.FullName ?? v.Pet?.Owner?.Email)};{v.NextDueDate:dd.MM.yyyy};{durum}");
            }

            return File(new UTF8Encoding(true).GetBytes(sb.ToString()), "text/csv; charset=utf-8", $"asi-{DateTime.Today:yyyyMMdd}.csv");
        }

        private async Task<List<VetSummaryRow>> GetVetRowsAsync(DateTime start, DateTime end)
        {
            var endExclusive = end.AddDays(1);
            var q = _context.Appointments
                .AsNoTracking()
                .Where(a => a.AppointmentDateTime >= start && a.AppointmentDateTime < endExclusive);

            if (!User.IsInRole("Admin"))
            {
                var userId = _userManager.GetUserId(User);
                var vetId = await _context.Veterinarians
                    .AsNoTracking()
                    .Where(v => v.UserId == userId)
                    .Select(v => (int?)v.Id)
                    .FirstOrDefaultAsync();

                q = vetId.HasValue ? q.Where(a => a.VeterinarianId == vetId.Value) : q.Where(_ => false);
            }

            return await q
                .GroupBy(a => new
                {
                    a.VeterinarianId,
                    VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : "-",
                    ClinicName = a.Veterinarian != null && a.Veterinarian.Clinic != null ? a.Veterinarian.Clinic.Name : "-"
                })
                .Select(g => new VetSummaryRow
                {
                    VeterinarianId = g.Key.VeterinarianId,
                    VeterinarianName = g.Key.VeterinarianName,
                    ClinicName = g.Key.ClinicName,
                    TotalCount = g.Count(),
                    CompletedCount = g.Sum(a => a.Status == AppointmentStatus.Completed ? 1 : 0),
                    CancelledCount = g.Sum(a => a.Status == AppointmentStatus.Cancelled ? 1 : 0),
                    Revenue = g.Sum(a => a.Status == AppointmentStatus.Completed && a.Service != null ? a.Service.Price : 0m)
                })
                .OrderByDescending(x => x.Revenue)
                .ToListAsync();
        }

        private Task<List<VaccineRecord>> GetDueVaccinationsAsync()
        {
            return _vaccineService.GetVaccinesAsync(string.Empty, isStaff: true, filter: "due");
        }

        private static (DateTime Start, DateTime End) GetRange(DateTime? from, DateTime? to)
        {
            var s = (from ?? DateTime.Today.AddDays(-30)).Date;
            var e = (to ?? DateTime.Today).Date;
            return e < s ? (e, s) : (s, e);
        }

        private static string Csv(string? val)
        {
            val ??= "";
            return val.Contains(';') || val.Contains('"') || val.Contains('\n')
                ? $"\"{val.Replace("\"", "\"\"")}\""
                : val;
        }
    }
}