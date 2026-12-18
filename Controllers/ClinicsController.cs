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

            return View(new ClinicsIndexViewModel
            {
                Clinics = clinics,
                Services = services,
                SelectedClinicId = clinicId,
                SearchTerm = search ?? string.Empty
            });
        }

        // GET: /Clinics/CreateClinic
        [Authorize(Roles = "Admin")]
        public IActionResult CreateClinic()
        {
            return View("ClinicForm", new ClinicFormViewModel());
        }

        // POST: /Clinics/CreateClinic
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateClinic(ClinicFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                return View("ClinicForm", vm);
            }

            var clinic = new Clinic
            {
                Name = vm.Name.Trim(),
                Address = vm.Address.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(vm.PhoneNumber) ? null : vm.PhoneNumber.Trim(),
                WorkingHours = string.IsNullOrWhiteSpace(vm.WorkingHours) ? null : vm.WorkingHours.Trim()
            };

            _context.Clinics.Add(clinic);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Klinik başarıyla eklendi.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Clinics/EditClinic/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditClinic(int id)
        {
            var clinic = await _context.Clinics
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id);
            if (clinic == null)
            {
                return NotFound();
            }

            var vm = new ClinicFormViewModel
            {
                Id = clinic.Id,
                Name = clinic.Name,
                Address = clinic.Address,
                PhoneNumber = clinic.PhoneNumber,
                WorkingHours = clinic.WorkingHours
            };

            return View("ClinicForm", vm);
        }

        // POST: /Clinics/EditClinic/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditClinic(int id, ClinicFormViewModel vm)
        {
            if (id != vm.Id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                return View("ClinicForm", vm);
            }

            var clinic = await _context.Clinics.FindAsync(id);
            if (clinic == null)
            {
                return NotFound();
            }

            clinic.Name = vm.Name.Trim();
            clinic.Address = vm.Address.Trim();
            clinic.PhoneNumber = string.IsNullOrWhiteSpace(vm.PhoneNumber) ? null : vm.PhoneNumber.Trim();
            clinic.WorkingHours = string.IsNullOrWhiteSpace(vm.WorkingHours) ? null : vm.WorkingHours.Trim();

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Klinik bilgileri güncellendi.";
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
            var vm = new ServiceFormViewModel
            {
                ClinicId = clinicId,
                DurationMinutes = 30,
                ClinicList = await GetClinicSelectListAsync(clinicId)
            };
            return View("ServiceForm", vm);
        }

        // POST: /Clinics/CreateService
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateService(ServiceFormViewModel vm)
        {
            if (vm.ClinicId.HasValue && !await _context.Clinics.AnyAsync(c => c.Id == vm.ClinicId.Value))
            {
                ModelState.AddModelError(nameof(ServiceFormViewModel.ClinicId), "Geçerli bir klinik seçiniz.");
            }

            if (!ModelState.IsValid)
            {
                vm.ClinicList = await GetClinicSelectListAsync(vm.ClinicId);
                return View("ServiceForm", vm);
            }

            var service = new Service
            {
                ClinicId = vm.ClinicId!.Value,
                Name = vm.Name.Trim(),
                Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim(),
                DurationMinutes = vm.DurationMinutes!.Value,
                Price = vm.Price!.Value
            };

            _context.Services.Add(service);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Hizmet başarıyla eklendi.";
            return RedirectToAction(nameof(Index), new { clinicId = service.ClinicId });
        }

        // GET: /Clinics/EditService/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditService(int id)
        {
            var service = await _context.Services
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id);
            if (service == null)
            {
                return NotFound();
            }

            var vm = new ServiceFormViewModel
            {
                Id = service.Id,
                ClinicId = service.ClinicId,
                Name = service.Name,
                Description = service.Description,
                DurationMinutes = service.DurationMinutes,
                Price = service.Price,
                ClinicList = await GetClinicSelectListAsync(service.ClinicId)
            };

            return View("ServiceForm", vm);
        }

        // POST: /Clinics/EditService/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> EditService(int id, ServiceFormViewModel vm)
        {
            if (id != vm.Id)
            {
                return BadRequest();
            }

            if (vm.ClinicId.HasValue && !await _context.Clinics.AnyAsync(c => c.Id == vm.ClinicId.Value))
            {
                ModelState.AddModelError(nameof(ServiceFormViewModel.ClinicId), "Geçerli bir klinik seçiniz.");
            }

            if (!ModelState.IsValid)
            {
                vm.ClinicList = await GetClinicSelectListAsync(vm.ClinicId);
                return View("ServiceForm", vm);
            }

            var service = await _context.Services.FindAsync(id);
            if (service == null)
            {
                return NotFound();
            }

            service.ClinicId = vm.ClinicId!.Value;
            service.Name = vm.Name.Trim();
            service.Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim();
            service.DurationMinutes = vm.DurationMinutes!.Value;
            service.Price = vm.Price!.Value;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Hizmet bilgileri güncellendi.";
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

        private async Task<IEnumerable<SelectListItem>> GetClinicSelectListAsync(int? selectedId = null)
        {
            var clinics = await _context.Clinics
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            return new SelectList(clinics, "Id", "Name", selectedId);
        }
    }
}