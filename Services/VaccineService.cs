using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Services
{
    public class VaccineService
    {
        private readonly VetKlinikDbContext _context;

        public VaccineService(VetKlinikDbContext context)
        {
            _context = context;
        }

        public async Task<List<VaccineRecord>> GetVaccinesAsync(
            string userId,
            bool isStaff,
            int? petId = null,
            string? filter = null,
            string? petName = null)
        {
            var query = _context.VaccineRecords
                .AsNoTracking()
                .Include(v => v.Pet)
                    .ThenInclude(p => p!.Owner)
                .AsQueryable();

            if (!isStaff)
            {
                query = query.Where(v => v.Pet != null && v.Pet.OwnerId == userId);
            }

            if (petId.HasValue)
            {
                query = query.Where(v => v.PetId == petId.Value);
            }

            if (!string.IsNullOrWhiteSpace(petName))
            {
                var term = petName.Trim().ToLower();
                query = query.Where(v => v.Pet != null && v.Pet.Name.ToLower().Contains(term));
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            var threshold = today.AddDays(30);

            var allMatching = await query
                .OrderByDescending(v => v.AdministeredDate)
                .ThenByDescending(v => v.Id)
                .ToListAsync();

            var renewedIds = GetRenewedRecordIds(allMatching);

            if (string.Equals(filter, "overdue", StringComparison.OrdinalIgnoreCase))
            {
                return allMatching
                    .Where(v => !renewedIds.Contains(v.Id) && v.NextDueDate.HasValue && v.NextDueDate.Value < today)
                    .ToList();
            }

            if (string.Equals(filter, "upcoming", StringComparison.OrdinalIgnoreCase))
            {
                return allMatching
                    .Where(v => !renewedIds.Contains(v.Id) && v.NextDueDate.HasValue && v.NextDueDate.Value >= today && v.NextDueDate.Value <= threshold)
                    .ToList();
            }

            if (string.Equals(filter, "due", StringComparison.OrdinalIgnoreCase))
            {
                return allMatching
                    .Where(v => !renewedIds.Contains(v.Id) && v.NextDueDate.HasValue && v.NextDueDate.Value <= threshold)
                    .OrderBy(v => v.NextDueDate)
                    .ToList();
            }

            return allMatching;
        }

        public static HashSet<int> GetRenewedRecordIds(IEnumerable<VaccineRecord> records)
        {
            return records
                .GroupBy(r => (r.PetId, Name: r.VaccineName.Trim().ToLowerInvariant()))
                .SelectMany(g => g
                    .OrderByDescending(r => r.AdministeredDate)
                    .ThenByDescending(r => r.Id)
                    .Skip(1)
                    .Select(r => r.Id))
                .ToHashSet();
        }

        public async Task<Dictionary<int, List<Appointment>>> GetActiveVaccineAppointmentsAsync(IEnumerable<int> petIds)
        {
            var ids = petIds.Distinct().ToList();
            if (ids.Count == 0)
                return new Dictionary<int, List<Appointment>>();

            var now = DateTime.Now;
            var appointments = await _context.Appointments
                .AsNoTracking()
                .Include(a => a.Service)
                .Where(a => ids.Contains(a.PetId)
                         && (a.Status == AppointmentStatus.Confirmed
                             || (a.Status == AppointmentStatus.Pending && a.AppointmentDateTime > now))
                         && a.Service != null
                         && a.Service.Name.Contains("Aşı"))
                .OrderBy(a => a.AppointmentDateTime)
                .ToListAsync();

            return appointments
                .GroupBy(a => a.PetId)
                .ToDictionary(g => g.Key, g => g.ToList());
        }

        public static Appointment? FindMatchingAppointment(
            VaccineRecord record,
            Dictionary<int, List<Appointment>> activeByPet)
        {
            if (!activeByPet.TryGetValue(record.PetId, out var list) || list.Count == 0)
                return null;

            var key = record.VaccineName.Trim();
            if (string.IsNullOrEmpty(key))
                return null;

            return list.FirstOrDefault(a =>
                !string.IsNullOrWhiteSpace(a.Notes) &&
                a.Notes.Contains(key, StringComparison.OrdinalIgnoreCase));
        }
    }
}