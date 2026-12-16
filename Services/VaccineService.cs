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

            if (string.Equals(filter, "overdue", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(v => v.NextDueDate.HasValue && v.NextDueDate.Value < today);
            }
            else if (string.Equals(filter, "upcoming", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(v => v.NextDueDate.HasValue && v.NextDueDate.Value >= today && v.NextDueDate.Value <= threshold);
            }

            return await query
                .OrderByDescending(v => v.AdministeredDate)
                .ThenByDescending(v => v.Id)
                .ToListAsync();
        }
    }
}