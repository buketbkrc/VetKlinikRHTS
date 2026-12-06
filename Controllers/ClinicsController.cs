using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers
{
    public class ClinicsController : Controller
    {
        private readonly VetKlinikDbContext _context;

        public ClinicsController(VetKlinikDbContext context)
        {
            _context = context;
        }

        // GET: /Clinics
        [AllowAnonymous]
        public async Task<IActionResult> Index(int? clinicId, string? search)
        {
            var clinics = await _context.Clinics
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            var servicesQuery = _context.Services
                .AsNoTracking()
                .Include(s => s.Clinic)
                .AsQueryable();

            if (clinicId.HasValue && clinicId.Value > 0)
            {
                servicesQuery = servicesQuery.Where(s => s.ClinicId == clinicId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                servicesQuery = servicesQuery.Where(s =>
                    s.Name.ToLower().Contains(term) ||
                    (s.Description != null && s.Description.ToLower().Contains(term)));
            }

            var services = await servicesQuery
                .OrderBy(s => s.Clinic!.Name)
                .ThenBy(s => s.Name)
                .ToListAsync();

            ViewBag.Clinics = clinics;
            ViewBag.SelectedClinicId = clinicId;
            ViewBag.SearchTerm = search;

            return View(services);
        }

        // GET: /Clinics/CreateClinic
        [Authorize(Roles = "Admin")]
        public IActionResult CreateClinic()
        {
            return View("ClinicForm", new Clinic());
        }

        // POST: /Clinics/CreateClinic
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateClinic(Clinic clinic)
        {
            if (!ModelState.IsValid)
            {
                return View("ClinicForm", clinic);
            }

            _context.Clinics.Add(clinic);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Klinik başarıyla eklendi.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Clinics/EditClinic/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditClinic(int id)
        {
            var clinic = await _context.Clinics.FindAsync(id);
            if (clinic == null)
            {
                return NotFound();
            }

            return View("ClinicForm", clinic);
        }

        // POST: /Clinics/EditClinic/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditClinic(int id, Clinic clinic)
        {
            if (id != clinic.Id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                return View("ClinicForm", clinic);
            }

            try
            {
                _context.Update(clinic);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Klinik bilgileri güncellendi.";
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _context.Clinics.AnyAsync(c => c.Id == id))
                {
                    return NotFound();
                }
                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: /Clinics/DeleteClinic/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteClinic(int id)
        {
            var clinic = await _context.Clinics.FindAsync(id);
            if (clinic == null)
            {
                return NotFound();
            }

            bool hasDependencies =
                await _context.Services.AnyAsync(s => s.ClinicId == id) ||
                await _context.Veterinarians.AnyAsync(v => v.ClinicId == id);

            if (hasDependencies)
            {
                TempData["ErrorMessage"] = "Bu kliniğe bağlı hizmet veya veteriner hekim kayıtları bulunduğu için klinik silinemez.";
                return RedirectToAction(nameof(Index));
            }

            _context.Clinics.Remove(clinic);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Klinik silindi.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Clinics/CreateService
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateService(int? clinicId)
        {
            await PopulateClinicsDropDown(clinicId);
            return View("ServiceForm", new Service
            {
                ClinicId = clinicId ?? 0,
                DurationMinutes = 30
            });
        }

        // POST: /Clinics/CreateService
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateService(Service service)
        {
            if (!await _context.Clinics.AnyAsync(c => c.Id == service.ClinicId))
            {
                ModelState.AddModelError(nameof(Service.ClinicId), "Geçerli bir klinik seçiniz.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateClinicsDropDown(service.ClinicId);
                return View("ServiceForm", service);
            }

            _context.Services.Add(service);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Hizmet başarıyla eklendi.";
            return RedirectToAction(nameof(Index), new { clinicId = service.ClinicId });
        }

        // GET: /Clinics/EditService/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditService(int id)
        {
            var service = await _context.Services.FindAsync(id);
            if (service == null)
            {
                return NotFound();
            }

            await PopulateClinicsDropDown(service.ClinicId);
            return View("ServiceForm", service);
        }

        // POST: /Clinics/EditService/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditService(int id, Service service)
        {
            if (id != service.Id)
            {
                return BadRequest();
            }

            if (!await _context.Clinics.AnyAsync(c => c.Id == service.ClinicId))
            {
                ModelState.AddModelError(nameof(Service.ClinicId), "Geçerli bir klinik seçiniz.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateClinicsDropDown(service.ClinicId);
                return View("ServiceForm", service);
            }

            try
            {
                _context.Update(service);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Hizmet bilgileri güncellendi.";
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _context.Services.AnyAsync(s => s.Id == id))
                {
                    return NotFound();
                }
                throw;
            }

            return RedirectToAction(nameof(Index), new { clinicId = service.ClinicId });
        }

        // POST: /Clinics/DeleteService/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteService(int id)
        {
            var service = await _context.Services.FindAsync(id);
            if (service == null)
            {
                return NotFound();
            }

            bool hasAppointments = await _context.Appointments.AnyAsync(a => a.ServiceId == id);
            if (hasAppointments)
            {
                TempData["ErrorMessage"] = "Bu hizmete ait randevu kayıtları bulunduğu için hizmet silinemez.";
                return RedirectToAction(nameof(Index));
            }

            var links = await _context.VeterinarianServices
                .Where(vs => vs.ServiceId == id)
                .ToListAsync();
            if (links.Count > 0)
            {
                _context.VeterinarianServices.RemoveRange(links);
            }

            _context.Services.Remove(service);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Hizmet silindi.";
            return RedirectToAction(nameof(Index));
        }

        private async Task PopulateClinicsDropDown(int? selectedId = null)
        {
            var clinics = await _context.Clinics
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            ViewBag.ClinicList = new SelectList(clinics, "Id", "Name", selectedId);
        }
    }
}