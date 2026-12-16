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
    [Route("api/appointments")]
    [Authorize]
    public class AppointmentsApiController : ControllerBase
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly AppointmentService _appointmentService;

        public AppointmentsApiController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager,
            AppointmentService appointmentService)
        {
            _context = context;
            _userManager = userManager;
            _appointmentService = appointmentService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] AppointmentStatus? status = null)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var isAdmin = User.IsInRole("Admin");
            var isVet = User.IsInRole("Veteriner");

            var query = _context.Appointments
                .AsNoTracking()
                .Include(a => a.Pet)
                .Include(a => a.Veterinarian)
                .Include(a => a.Service)
                .AsQueryable();

            if (isVet && !isAdmin)
            {
                var vetId = await GetCurrentVetIdAsync(userId);
                query = vetId.HasValue
                    ? query.Where(a => a.VeterinarianId == vetId.Value)
                    : query.Where(_ => false);
            }
            else if (!isAdmin)
            {
                query = query.Where(a => a.Pet != null && a.Pet.OwnerId == userId);
            }

            if (status.HasValue)
            {
                query = query.Where(a => a.Status == status.Value);
            }

            var items = await query
                .OrderByDescending(a => a.AppointmentDateTime)
                .Select(a => new AppointmentApiDto
                {
                    Id = a.Id,
                    AppointmentDateTime = a.AppointmentDateTime,
                    Status = a.Status.ToString(),
                    PetId = a.PetId,
                    PetName = a.Pet != null ? a.Pet.Name : null,
                    VeterinarianId = a.VeterinarianId,
                    VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : null,
                    ServiceId = a.ServiceId,
                    ServiceName = a.Service != null ? a.Service.Name : null,
                    Notes = a.Notes,
                    ExaminationNote = a.ExaminationNote
                })
                .ToListAsync();

            return Ok(items);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var item = await _context.Appointments
                .AsNoTracking()
                .Include(a => a.Pet)
                .Include(a => a.Veterinarian)
                .Include(a => a.Service)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (item == null)
                return NotFound();

            var isAdmin = User.IsInRole("Admin");
            var isVet = User.IsInRole("Veteriner");

            if (!isAdmin)
            {
                if (isVet)
                {
                    var vetId = await GetCurrentVetIdAsync(userId);
                    if (!vetId.HasValue || item.VeterinarianId != vetId.Value)
                        return Forbid();
                }
                else if (item.Pet?.OwnerId != userId)
                {
                    return Forbid();
                }
            }

            return Ok(new AppointmentApiDto
            {
                Id = item.Id,
                AppointmentDateTime = item.AppointmentDateTime,
                Status = item.Status.ToString(),
                PetId = item.PetId,
                PetName = item.Pet?.Name,
                VeterinarianId = item.VeterinarianId,
                VeterinarianName = item.Veterinarian?.FullName,
                ServiceId = item.ServiceId,
                ServiceName = item.Service?.Name,
                Notes = item.Notes,
                ExaminationNote = item.ExaminationNote
            });
        }

        [HttpGet("available-slots")]
        public async Task<IActionResult> GetAvailableSlots([FromQuery] int serviceId, [FromQuery] DateOnly date)
        {
            if (serviceId <= 0)
                return BadRequest(new { message = "Geçerli bir hizmet seçiniz." });

            var slots = await _appointmentService.GetAvailableSlotsAsync(serviceId, date);
            if (slots == null)
                return NotFound(new { message = "Hizmet bulunamadı." });

            return Ok(slots);
        }

        [HttpPost]
        [Authorize(Roles = "Üye,Admin")]
        public async Task<IActionResult> Create([FromBody] CreateAppointmentRequest request)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _appointmentService.CreateAppointmentAsync(
                userId,
                User.IsInRole("Admin"),
                request.PetId,
                request.VeterinarianId,
                request.ServiceId,
                request.AppointmentDateTime,
                request.Notes);

            if (!result.Success)
                return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

            var appointment = result.Appointment!;
            return CreatedAtAction(nameof(GetById), new { id = appointment.Id }, new AppointmentApiDto
            {
                Id = appointment.Id,
                AppointmentDateTime = appointment.AppointmentDateTime,
                Status = appointment.Status.ToString(),
                PetId = appointment.PetId,
                PetName = appointment.Pet?.Name,
                VeterinarianId = appointment.VeterinarianId,
                VeterinarianName = appointment.Veterinarian?.FullName,
                ServiceId = appointment.ServiceId,
                ServiceName = appointment.Service?.Name,
                Notes = appointment.Notes,
                ExaminationNote = appointment.ExaminationNote
            });
        }

        [HttpPatch("{id:int}/status")]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateAppointmentStatusRequest request)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _appointmentService.UpdateStatusAsync(
                id,
                request.Status,
                userId,
                User.IsInRole("Admin"),
                request.ExaminationNote);

            if (!result.Success)
                return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

            return Ok(new
            {
                id = result.Appointment!.Id,
                status = result.Appointment.Status.ToString(),
                examinationNote = result.Appointment.ExaminationNote
            });
        }

        private Task<int?> GetCurrentVetIdAsync(string userId) =>
            _context.Veterinarians
                .AsNoTracking()
                .Where(v => v.UserId == userId)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();
    }

    public sealed class AppointmentApiDto
    {
        public int Id { get; set; }
        public DateTime AppointmentDateTime { get; set; }
        public string Status { get; set; } = string.Empty;
        public int PetId { get; set; }
        public string? PetName { get; set; }
        public int VeterinarianId { get; set; }
        public string? VeterinarianName { get; set; }
        public int ServiceId { get; set; }
        public string? ServiceName { get; set; }
        public string? Notes { get; set; }
        public string? ExaminationNote { get; set; }
    }

    public sealed class CreateAppointmentRequest
    {
        public int PetId { get; set; }
        public int VeterinarianId { get; set; }
        public int ServiceId { get; set; }
        public DateTime AppointmentDateTime { get; set; }
        public string? Notes { get; set; }
    }

    public sealed class UpdateAppointmentStatusRequest
    {
        public AppointmentStatus Status { get; set; }
        public string? ExaminationNote { get; set; }
    }
}