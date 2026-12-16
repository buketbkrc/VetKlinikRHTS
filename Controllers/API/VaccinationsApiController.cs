using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;
using VetKlinikRHTS.Services;

namespace VetKlinikRHTS.Controllers.API
{
    [ApiController]
    [Route("api/vaccinations")]
    [Authorize]
    public class VaccinationsApiController : ControllerBase
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly VaccineService _vaccineService;

        public VaccinationsApiController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager,
            VaccineService vaccineService)
        {
            _context = context;
            _userManager = userManager;
            _vaccineService = vaccineService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int? petId = null, [FromQuery] string? filter = null)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");
            var records = await _vaccineService.GetVaccinesAsync(userId, isStaff, petId, filter);

            return Ok(records.Select(ToDto).ToList());
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var record = await _context.VaccineRecords
                .AsNoTracking()
                .Include(v => v.Pet)
                    .ThenInclude(p => p!.Owner)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (record == null)
                return NotFound();

            var isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");
            if (!isStaff && record.Pet?.OwnerId != userId)
                return Forbid();

            return Ok(ToDto(record));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Create([FromBody] CreateVaccinationRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.VaccineName))
                return BadRequest(new { message = "Aşı adı zorunludur." });

            if (request.NextDueDate.HasValue && request.NextDueDate.Value < request.AdministeredDate)
                return BadRequest(new { message = "Sonraki doz tarihi uygulama tarihinden önce olamaz." });

            var pet = await _context.Pets
                .AsNoTracking()
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(p => p.Id == request.PetId);

            if (pet == null)
                return BadRequest(new { message = "Geçerli bir evcil hayvan seçiniz." });

            var record = new VaccineRecord
            {
                PetId = request.PetId,
                VaccineName = request.VaccineName.Trim(),
                AdministeredDate = request.AdministeredDate,
                NextDueDate = request.NextDueDate,
                BatchNumber = string.IsNullOrWhiteSpace(request.BatchNumber) ? null : request.BatchNumber.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
            };

            _context.VaccineRecords.Add(record);
            await _context.SaveChangesAsync();

            record.Pet = pet;
            return CreatedAtAction(nameof(GetById), new { id = record.Id }, ToDto(record));
        }

        private static VaccinationApiDto ToDto(VaccineRecord record) => new()
        {
            Id = record.Id,
            PetId = record.PetId,
            PetName = record.Pet?.Name,
            OwnerName = record.Pet?.Owner?.FullName,
            VaccineName = record.VaccineName,
            AdministeredDate = record.AdministeredDate,
            NextDueDate = record.NextDueDate,
            BatchNumber = record.BatchNumber,
            Notes = record.Notes
        };
    }

    public sealed class VaccinationApiDto
    {
        public int Id { get; set; }
        public int PetId { get; set; }
        public string? PetName { get; set; }
        public string? OwnerName { get; set; }
        public string VaccineName { get; set; } = string.Empty;
        public DateOnly AdministeredDate { get; set; }
        public DateOnly? NextDueDate { get; set; }
        public string? BatchNumber { get; set; }
        public string? Notes { get; set; }
    }

    public sealed class CreateVaccinationRequest
    {
        public int PetId { get; set; }
        public string VaccineName { get; set; } = string.Empty;
        public DateOnly AdministeredDate { get; set; }
        public DateOnly? NextDueDate { get; set; }
        public string? BatchNumber { get; set; }
        public string? Notes { get; set; }
    }
}