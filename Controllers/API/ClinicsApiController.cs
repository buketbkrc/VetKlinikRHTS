using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;

namespace VetKlinikRHTS.Controllers.API
{
    [ApiController]
    [Route("api/clinics")]
    [Authorize]
    public class ClinicsApiController : ControllerBase
    {
        private readonly VetKlinikDbContext _context;

        public ClinicsApiController(VetKlinikDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var clinics = await _context.Clinics
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .Select(c => new ClinicApiDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Address = c.Address,
                    Phone = c.PhoneNumber,
                    WorkingHours = c.WorkingHours
                })
                .ToListAsync();

            return Ok(clinics);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var clinic = await _context.Clinics
                .AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => new ClinicApiDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Address = c.Address,
                    Phone = c.PhoneNumber,
                    WorkingHours = c.WorkingHours
                })
                .FirstOrDefaultAsync();

            if (clinic == null)
                return NotFound();

            return Ok(clinic);
        }

        [HttpGet("{id:int}/services")]
        public async Task<IActionResult> GetServices(int id)
        {
            var exists = await _context.Clinics
                .AsNoTracking()
                .AnyAsync(c => c.Id == id);

            if (!exists)
                return NotFound();

            var services = await _context.Services
                .AsNoTracking()
                .Where(s => s.ClinicId == id)
                .OrderBy(s => s.Name)
                .Select(s => new ClinicServiceApiDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    Description = s.Description,
                    DurationMinutes = s.DurationMinutes,
                    Price = s.Price,
                    ClinicId = s.ClinicId
                })
                .ToListAsync();

            return Ok(services);
        }
    }

    public sealed class ClinicApiDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? WorkingHours { get; set; }
    }

    public sealed class ClinicServiceApiDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int DurationMinutes { get; set; }
        public decimal Price { get; set; }
        public int ClinicId { get; set; }
    }
}