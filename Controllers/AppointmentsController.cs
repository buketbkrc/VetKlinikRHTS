using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers
{
    [Authorize(Roles = "Üye")]
    public class AppointmentsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AppointmentsController(VetKlinikDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            var appointments = await _context.Appointments
                .Include(a => a.Pet)
                .Include(a => a.Veterinarian)
                .Include(a => a.Service)
                .Where(a => a.Pet != null && a.Pet.OwnerId == userId)
                .OrderByDescending(a => a.AppointmentDateTime)
                .ToListAsync();

            return View(appointments);
        }

        [HttpGet]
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
        public async Task<IActionResult> Create(Appointment model)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            // Sunucu tarafında sabitlenen alanlar
            model.Status = AppointmentStatus.Pending;
            ModelState.Remove(nameof(Appointment.Status));

            // Seçilen hasta gerçekten bu üyeye mi ait?
            var ownsPet = await _context.Pets
                .AnyAsync(p => p.Id == model.PetId && p.OwnerId == userId);

            if (!ownsPet)
            {
                ModelState.AddModelError(nameof(Appointment.PetId), "Geçerli bir evcil hayvan seçiniz.");
            }

            if (!ModelState.IsValid)
            {
                await LoadCreateFormDataAsync(userId);
                return View(model);
            }

            _context.Appointments.Add(model);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private async Task LoadCreateFormDataAsync(string userId)
        {
            var userPets = await _context.Pets
                .Where(p => p.OwnerId == userId)
                .OrderBy(p => p.Name)
                .ToListAsync();

            var vets = await _context.Veterinarians
                .Where(v => v.IsActive)
                .OrderBy(v => v.FullName)
                .ToListAsync();

            var services = await _context.Services
                .OrderBy(s => s.Name)
                .ToListAsync();

            // Hekimlerin randevu sayıları (iptal edilenler hariç)
            var vetCounts = await _context.Appointments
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