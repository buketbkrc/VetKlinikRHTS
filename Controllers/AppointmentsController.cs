using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers
{
    [Authorize]
    public class AppointmentsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AppointmentsController(VetKlinikDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(AppointmentStatus? statusFilter = null)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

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

            if (statusFilter.HasValue)
            {
                query = query.Where(a => a.Status == statusFilter.Value);
            }

            var appointments = await query
                .OrderByDescending(a => a.AppointmentDateTime)
                .ToListAsync();

            ViewBag.StatusFilter = statusFilter;
            return View(appointments);
        }

        [HttpGet]
        [Authorize(Roles = "Üye")]
        public async Task<IActionResult> Create()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            await LoadCreateFormDataAsync(userId);

            return View(new Appointment
            {
                AppointmentDateTime = DateTime.Today.AddDays(1).AddHours(10)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Üye")]
        public async Task<IActionResult> Create(Appointment model)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            model.Status = AppointmentStatus.Pending;
            ModelState.Remove(nameof(Appointment.Status));

            var ownsPet = await _context.Pets
                .AnyAsync(p => p.Id == model.PetId && p.OwnerId == userId);

            if (!ownsPet)
            {
                ModelState.AddModelError(nameof(Appointment.PetId), "Geçerli bir evcil hayvan seçiniz.");
            }

            if (model.AppointmentDateTime <= DateTime.Now)
            {
                ModelState.AddModelError(nameof(Appointment.AppointmentDateTime), "Randevu tarihi ve saati ileri bir zaman olmalıdır.");
            }

            var service = await _context.Services
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == model.ServiceId);

            if (service == null)
            {
                ModelState.AddModelError(nameof(Appointment.ServiceId), "Geçerli bir hizmet seçiniz.");
            }

            var vet = await _context.Veterinarians
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == model.VeterinarianId && v.IsActive);

            if (vet == null)
            {
                ModelState.AddModelError(nameof(Appointment.VeterinarianId), "Geçerli ve aktif bir veteriner hekim seçiniz.");
            }

            if (service != null && vet != null && service.ClinicId != vet.ClinicId)
            {
                ModelState.AddModelError(nameof(Appointment.VeterinarianId), "Seçilen veteriner hekim bu hizmeti sunan klinikte görev yapmıyor.");
            }

            if (vet != null && service != null && model.AppointmentDateTime > DateTime.Now)
            {
                var start = model.AppointmentDateTime;
                var duration = service.DurationMinutes > 0 ? service.DurationMinutes : 30;
                var end = start.AddMinutes(duration);

                var candidateAppointments = await _context.Appointments
                    .AsNoTracking()
                    .Include(a => a.Service)
                    .Where(a => a.VeterinarianId == vet.Id && a.Status != AppointmentStatus.Cancelled)
                    .ToListAsync();

                bool hasConflict = candidateAppointments.Any(a =>
                {
                    var existingStart = a.AppointmentDateTime;
                    var existingDuration = a.Service?.DurationMinutes > 0 ? a.Service.DurationMinutes : 30;
                    var existingEnd = existingStart.AddMinutes(existingDuration);
                    return start < existingEnd && end > existingStart;
                });

                if (hasConflict)
                {
                    ModelState.AddModelError(nameof(Appointment.AppointmentDateTime), "Seçilen saat aralığında veteriner hekimin başka bir randevusu bulunuyor.");
                }
            }

            if (!ModelState.IsValid)
            {
                await LoadCreateFormDataAsync(userId);
                return View(model);
            }

            _context.Appointments.Add(model);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Randevu talebiniz oluşturuldu.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> UpdateStatus(int id, AppointmentStatus newStatus, AppointmentStatus? statusFilter = null)
        {
            var appointment = await _context.Appointments.FindAsync(id);
            if (appointment == null)
            {
                TempData["ErrorMessage"] = "Randevu bulunamadı.";
                return RedirectToAction(nameof(Index), new { statusFilter });
            }
            if (!User.IsInRole("Admin"))
            {
                var userId = _userManager.GetUserId(User);
                var vetId = await _context.Veterinarians
                    .AsNoTracking()
                    .Where(v => v.UserId == userId)
                    .Select(v => (int?)v.Id)
                    .FirstOrDefaultAsync();

                if (!vetId.HasValue || appointment.VeterinarianId != vetId.Value)
                {
                    TempData["ErrorMessage"] = "Yalnızca kendi randevularınızın durumunu güncelleyebilirsiniz.";
                    return RedirectToAction(nameof(Index), new { statusFilter });
                }
            }

            bool isValidTransition = (appointment.Status, newStatus) switch
            {
                (AppointmentStatus.Pending, AppointmentStatus.Confirmed) => true,
                (AppointmentStatus.Pending, AppointmentStatus.Cancelled) => true,
                (AppointmentStatus.Confirmed, AppointmentStatus.Completed) => true,
                (AppointmentStatus.Confirmed, AppointmentStatus.Cancelled) => true,
                _ => false
            };

            if (!isValidTransition)
            {
                TempData["ErrorMessage"] = "Bu randevu için seçilen durum geçişi geçerli değil.";
                return RedirectToAction(nameof(Index), new { statusFilter });
            }

            appointment.Status = newStatus;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = newStatus switch
            {
                AppointmentStatus.Confirmed => "Randevu onaylandı.",
                AppointmentStatus.Completed => "Randevu tamamlandı olarak işaretlendi.",
                AppointmentStatus.Cancelled => "Randevu iptal edildi.",
                _ => "Randevu durumu güncellendi."
            };

            return RedirectToAction(nameof(Index), new { statusFilter });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Üye")]
        public async Task<IActionResult> Cancel(int id)
        {
            var userId = _userManager.GetUserId(User);

            var appointment = await _context.Appointments
                .Include(a => a.Pet)
                .FirstOrDefaultAsync(a => a.Id == id && a.Pet != null && a.Pet.OwnerId == userId);

            if (appointment == null)
            {
                TempData["ErrorMessage"] = "Randevu bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            if (appointment.Status != AppointmentStatus.Pending)
            {
                TempData["ErrorMessage"] = "Yalnızca beklemedeki randevular iptal edilebilir.";
                return RedirectToAction(nameof(Index));
            }

            appointment.Status = AppointmentStatus.Cancelled;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Randevunuz iptal edildi.";
            return RedirectToAction(nameof(Index));
        }

        private async Task LoadCreateFormDataAsync(string userId)
        {
            var userPets = await _context.Pets
                .AsNoTracking()
                .Where(p => p.OwnerId == userId)
                .OrderBy(p => p.Name)
                .ToListAsync();

            var vets = await _context.Veterinarians
                .AsNoTracking()
                .Where(v => v.IsActive)
                .OrderBy(v => v.FullName)
                .ToListAsync();

            var services = await _context.Services
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .ToListAsync();

            var vetCounts = await _context.Appointments
                .AsNoTracking()
                .Where(a => a.Status != AppointmentStatus.Cancelled)
                .GroupBy(a => a.VeterinarianId)
                .Select(g => new { VetId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.VetId, x => x.Count);

            ViewBag.Pets = new SelectList(userPets, "Id", "Name");
            ViewBag.Veterinarians = new SelectList(vets, "Id", "FullName");
            ViewBag.Services = new SelectList(services, "Id", "Name");

            ViewBag.VetWorkloads = vets.Select(v => new VetWorkloadItem
            {
                VeterinarianId = v.Id,
                FullName = v.FullName,
                Specialization = v.Specialization,
                AppointmentCount = vetCounts.TryGetValue(v.Id, out var c) ? c : 0
            }).ToList();
        }
    }

    public class VetWorkloadItem
    {
        public int VeterinarianId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? Specialization { get; set; }
        public int AppointmentCount { get; set; }
    }
}