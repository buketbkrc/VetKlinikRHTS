using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers.API
{
    [ApiController]
    [Route("api/appointments")]
    [Authorize]
    public class AppointmentsApiController : ControllerBase
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AppointmentsApiController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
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
                var vetId = await _context.Veterinarians
                    .AsNoTracking()
                    .Where(v => v.UserId == userId)
                    .Select(v => (int?)v.Id)
                    .FirstOrDefaultAsync();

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
                    Notes = a.Notes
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
                    var vetId = await _context.Veterinarians
                        .AsNoTracking()
                        .Where(v => v.UserId == userId)
                        .Select(v => (int?)v.Id)
                        .FirstOrDefaultAsync();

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
                Notes = item.Notes
            });
        }

        [HttpPost]
        [Authorize(Roles = "Üye,Admin")]
        public async Task<IActionResult> Create([FromBody] CreateAppointmentRequest request)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var isAdmin = User.IsInRole("Admin");

            var pet = await _context.Pets
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == request.PetId);

            if (pet == null || (!isAdmin && pet.OwnerId != userId))
                return BadRequest(new { message = "Geçerli bir evcil hayvan seçiniz." });

            if (request.AppointmentDateTime <= DateTime.Now)
                return BadRequest(new { message = "Randevu tarihi ve saati ileri bir zaman olmalıdır." });

            var service = await _context.Services
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == request.ServiceId);

            if (service == null)
                return BadRequest(new { message = "Geçerli bir hizmet seçiniz." });

            var vet = await _context.Veterinarians
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == request.VeterinarianId && v.IsActive);

            if (vet == null)
                return BadRequest(new { message = "Geçerli ve aktif bir veteriner hekim seçiniz." });

            if (service.ClinicId != vet.ClinicId)
                return BadRequest(new { message = "Seçilen veteriner hekim bu hizmeti sunan klinikte görev yapmıyor." });

            var start = request.AppointmentDateTime;
            var duration = service.DurationMinutes > 0 ? service.DurationMinutes : 30;
            var end = start.AddMinutes(duration);

            var candidates = await _context.Appointments
                .AsNoTracking()
                .Include(a => a.Service)
                .Where(a => a.VeterinarianId == vet.Id && a.Status != AppointmentStatus.Cancelled)
                .ToListAsync();

            bool hasConflict = candidates.Any(a =>
            {
                var existingStart = a.AppointmentDateTime;
                var existingDuration = a.Service?.DurationMinutes > 0 ? a.Service.DurationMinutes : 30;
                var existingEnd = existingStart.AddMinutes(existingDuration);
                return start < existingEnd && end > existingStart;
            });

            if (hasConflict)
                return Conflict(new { message = "Seçilen saat aralığında veteriner hekimin başka bir randevusu bulunuyor." });

            var appointment = new Appointment
            {
                PetId = request.PetId,
                VeterinarianId = request.VeterinarianId,
                ServiceId = request.ServiceId,
                AppointmentDateTime = request.AppointmentDateTime,
                Status = AppointmentStatus.Pending,
                Notes = request.Notes
            };

            _context.Appointments.Add(appointment);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = appointment.Id }, new AppointmentApiDto
            {
                Id = appointment.Id,
                AppointmentDateTime = appointment.AppointmentDateTime,
                Status = appointment.Status.ToString(),
                PetId = appointment.PetId,
                PetName = pet.Name,
                VeterinarianId = appointment.VeterinarianId,
                VeterinarianName = vet.FullName,
                ServiceId = appointment.ServiceId,
                ServiceName = service.Name,
                Notes = appointment.Notes
            });
        }

        [HttpPatch("{id:int}/status")]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateAppointmentStatusRequest request)
        {
            var appointment = await _context.Appointments.FindAsync(id);
            if (appointment == null)
                return NotFound();

            if (User.IsInRole("Veteriner") && !User.IsInRole("Admin"))
            {
                var userId = _userManager.GetUserId(User);
                var vetId = await _context.Veterinarians
                    .AsNoTracking()
                    .Where(v => v.UserId == userId)
                    .Select(v => (int?)v.Id)
                    .FirstOrDefaultAsync();

                if (!vetId.HasValue || appointment.VeterinarianId != vetId.Value)
                    return Forbid();
            }

            bool isValidTransition = (appointment.Status, request.Status) switch
            {
                (AppointmentStatus.Pending, AppointmentStatus.Confirmed) => true,
                (AppointmentStatus.Pending, AppointmentStatus.Cancelled) => true,
                (AppointmentStatus.Confirmed, AppointmentStatus.Completed) => true,
                (AppointmentStatus.Confirmed, AppointmentStatus.Cancelled) => true,
                _ => false
            };

            if (!isValidTransition)
                return BadRequest(new { message = "Bu randevu için seçilen durum geçişi geçerli değil." });

            appointment.Status = request.Status;
            await _context.SaveChangesAsync();

            return Ok(new { id = appointment.Id, status = appointment.Status.ToString() });
        }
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
    }
}