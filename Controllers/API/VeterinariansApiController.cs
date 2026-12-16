using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers.API
{
    [ApiController]
    [Route("api/veterinarians")]
    [Authorize]
    public class VeterinariansApiController : ControllerBase
    {
        private readonly VetKlinikDbContext _context;

        public VeterinariansApiController(VetKlinikDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int? clinicId = null, [FromQuery] string? specialization = null)
        {
            var query = _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.Clinic)
                .Where(v => v.IsActive)
                .AsQueryable();

            if (clinicId.HasValue)
            {
                query = query.Where(v => v.ClinicId == clinicId.Value);
            }

            if (!string.IsNullOrWhiteSpace(specialization))
            {
                var term = specialization.Trim().ToLowerInvariant();
                query = query.Where(v => v.Specialization != null && v.Specialization.ToLower().Contains(term));
            }

            var result = await query
                .OrderBy(v => v.FullName)
                .Select(v => new VeterinarianApiDto
                {
                    Id = v.Id,
                    FullName = v.FullName,
                    Specialization = v.Specialization,
                    Biography = v.Biography,
                    ClinicId = v.ClinicId,
                    ClinicName = v.Clinic != null ? v.Clinic.Name : null,
                    ActiveAppointmentCount = _context.Appointments.Count(a =>
                        a.VeterinarianId == v.Id && a.Status != AppointmentStatus.Cancelled)
                })
                .ToListAsync();

            return Ok(result);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var vet = await _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.Clinic)
                .Where(v => v.Id == id)
                .Select(v => new VeterinarianApiDto
                {
                    Id = v.Id,
                    FullName = v.FullName,
                    Specialization = v.Specialization,
                    Biography = v.Biography,
                    ClinicId = v.ClinicId,
                    ClinicName = v.Clinic != null ? v.Clinic.Name : null,
                    ActiveAppointmentCount = _context.Appointments.Count(a =>
                        a.VeterinarianId == v.Id && a.Status != AppointmentStatus.Cancelled)
                })
                .FirstOrDefaultAsync();

            if (vet == null)
                return NotFound();

            return Ok(vet);
        }
    }

    public sealed class VeterinarianApiDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? Specialization { get; set; }
        public string? Biography { get; set; }
        public int ClinicId { get; set; }
        public string? ClinicName { get; set; }
        public int ActiveAppointmentCount { get; set; }
    }
}