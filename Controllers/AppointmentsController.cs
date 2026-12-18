using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;
using VetKlinikRHTS.Services;

namespace VetKlinikRHTS.Controllers
{
    [Authorize]
    public class AppointmentsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly AppointmentService _appointmentService;
        private readonly VaccineService _vaccineService;

        public AppointmentsController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager,
            AppointmentService appointmentService,
            VaccineService vaccineService)
        {
            _context = context;
            _userManager = userManager;
            _appointmentService = appointmentService;
            _vaccineService = vaccineService;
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

            return View(new AppointmentsIndexViewModel
            {
                Appointments = appointments,
                StatusFilter = statusFilter
            });
        }

        [HttpGet]
        [Authorize(Roles = "Üye")]
        public async Task<IActionResult> Create(int? petId = null, string? vaccineName = null)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            var vm = new AppointmentCreateViewModel
            {
                AppointmentDateTime = DateTime.Today.AddDays(1).AddHours(10),
                PetId = petId,
                Notes = string.IsNullOrWhiteSpace(vaccineName) ? null : vaccineName.Trim()
            };

            if (!string.IsNullOrWhiteSpace(vaccineName))
            {
                var vaccineServiceId = await _context.Services
                    .AsNoTracking()
                    .Where(s => s.Name.Contains("Aşı"))
                    .Select(s => (int?)s.Id)
                    .FirstOrDefaultAsync();

                if (vaccineServiceId.HasValue)
                    vm.ServiceId = vaccineServiceId.Value;
            }

            await LoadCreateFormDataAsync(vm, userId);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Üye")]
        public async Task<IActionResult> Create(AppointmentCreateViewModel vm)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            if (ModelState.IsValid)
            {
                var result = await _appointmentService.CreateAppointmentAsync(
                    userId,
                    isAdmin: false,
                    vm.PetId!.Value,
                    vm.VeterinarianId!.Value,
                    vm.ServiceId!.Value,
                    vm.AppointmentDateTime!.Value,
                    vm.Notes);

                if (result.Success)
                {
                    TempData["SuccessMessage"] = "Randevu talebiniz oluşturuldu.";
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(result.ErrorField ?? string.Empty, result.ErrorMessage ?? "Randevu oluşturulamadı.");
            }

            await LoadCreateFormDataAsync(vm, userId);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> UpdateStatus(
            int id,
            AppointmentStatus newStatus,
            AppointmentStatus? statusFilter = null,
            string? examinationNote = null)
        {
            var userId = _userManager.GetUserId(User);
            var result = await _appointmentService.UpdateStatusAsync(
                id,
                newStatus,
                userId,
                User.IsInRole("Admin"),
                examinationNote);

            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.ErrorMessage;
                return RedirectToAction(nameof(Index), new { statusFilter });
            }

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

        private async Task LoadCreateFormDataAsync(AppointmentCreateViewModel vm, string userId)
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
                .Include(s => s.Clinic)
                .OrderBy(s => s.Name)
                .Select(s => new
                {
                    s.Id,
                    Label = s.Clinic != null
                        ? $"{s.Name} ({s.Clinic.Name} - {s.DurationMinutes} dk)"
                        : $"{s.Name} ({s.DurationMinutes} dk)"
                })
                .ToListAsync();

            var vetCounts = await _context.Appointments
                .AsNoTracking()
                .Where(a => a.Status != AppointmentStatus.Cancelled)
                .GroupBy(a => a.VeterinarianId)
                .Select(g => new { VetId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.VetId, x => x.Count);

            var dueVaccines = await _vaccineService.GetVaccinesAsync(userId, isStaff: false, filter: "due");
            var activeByPet = await _vaccineService.GetActiveVaccineAppointmentsAsync(userPets.Select(p => p.Id));
            var today = DateOnly.FromDateTime(DateTime.Today);

            vm.Pets = new SelectList(userPets, "Id", "Name", vm.PetId);
            vm.Veterinarians = new SelectList(vets, "Id", "FullName", vm.VeterinarianId);
            vm.Services = new SelectList(services, "Id", "Label", vm.ServiceId);

            vm.DueVaccines = dueVaccines.Select(v => new DueVaccineOptionItem
            {
                PetId = v.PetId,
                VaccineName = v.VaccineName,
                NextDueDateText = v.NextDueDate?.ToString("dd.MM.yyyy") ?? "",
                IsOverdue = v.NextDueDate.HasValue && v.NextDueDate.Value < today,
                HasAppointment = VaccineService.FindMatchingAppointment(v, activeByPet) != null
            }).ToList();

            vm.VetWorkloads = vets.Select(v => new VetWorkloadItem
            {
                VeterinarianId = v.Id,
                FullName = v.FullName,
                Specialization = v.Specialization,
                AppointmentCount = vetCounts.TryGetValue(v.Id, out var c) ? c : 0
            }).ToList();
        }
    }
}