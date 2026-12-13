using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers
{
    [Authorize(Roles = "Admin,Veteriner")]
    public class ReportsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ReportsController(VetKlinikDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(DateTime? from, DateTime? to)
        {
            var (start, end) = GetRange(from, to);
            var rows = await GetVetRowsAsync(start, end);

            var dueLimit = DateOnly.FromDateTime(DateTime.Today.AddDays(30));
            var dueVac = await _context.VaccineRecords
                .AsNoTracking()
                .Include(v => v.Pet).ThenInclude(p => p!.Owner)
                .Where(v => v.NextDueDate != null && v.NextDueDate <= dueLimit)
                .OrderBy(v => v.NextDueDate)
                .ToListAsync();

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
            var limit = DateOnly.FromDateTime(DateTime.Today.AddDays(30));

            var list = await _context.VaccineRecords
                .AsNoTracking()
                .Include(v => v.Pet).ThenInclude(p => p!.Owner)
                .Where(v => v.NextDueDate != null && v.NextDueDate <= limit)
                .OrderBy(v => v.NextDueDate)
                .ToListAsync();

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
            var q = _context.Appointments
                .AsNoTracking()
                .Include(a => a.Veterinarian).ThenInclude(v => v!.Clinic)
                .Include(a => a.Service)
                .Where(a => a.AppointmentDateTime >= start && a.AppointmentDateTime < end.AddDays(1));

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

            var list = await q.ToListAsync();
            return list.GroupBy(a => a.VeterinarianId)
                .Select(g =>
                {
                    var vet = g.First().Veterinarian;
                    return new VetSummaryRow
                    {
                        VeterinarianId = g.Key,
                        VeterinarianName = vet?.FullName ?? "-",
                        ClinicName = vet?.Clinic?.Name ?? "-",
                        TotalCount = g.Count(),
                        CompletedCount = g.Count(a => a.Status == AppointmentStatus.Completed),
                        CancelledCount = g.Count(a => a.Status == AppointmentStatus.Cancelled),
                        Revenue = g.Where(a => a.Status == AppointmentStatus.Completed).Sum(a => a.Service?.Price ?? 0m)
                    };
                })
                .OrderByDescending(x => x.Revenue)
                .ToList();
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