using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers
{
    public class VeterinariansController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public VeterinariansController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        // GET: /Veterinarians
        [AllowAnonymous]
        public async Task<IActionResult> Index(int? clinicId, string? specialization, string? search)
        {
            var query = _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.Clinic)
                .Include(v => v.VeterinarianServices)
                    .ThenInclude(vs => vs.Service)
                .AsQueryable();

            if (clinicId.HasValue && clinicId.Value > 0)
            {
                query = query.Where(v => v.ClinicId == clinicId.Value);
            }

            if (!string.IsNullOrWhiteSpace(specialization))
            {
                var spec = specialization.Trim().ToLower();
                query = query.Where(v => v.Specialization.ToLower().Contains(spec));
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(v =>
                    v.FullName.ToLower().Contains(term) ||
                    v.Specialization.ToLower().Contains(term) ||
                    (v.Biography != null && v.Biography.ToLower().Contains(term)) ||
                    v.VeterinarianServices.Any(vs => vs.Service != null && vs.Service.Name.ToLower().Contains(term)));
            }

            var vets = await query
                .OrderByDescending(v => v.IsActive)
                .ThenBy(v => v.FullName)
                .ToListAsync();

            var vetIds = vets.Select(v => v.Id).ToList();
            var availabilities = vetIds.Count > 0
                ? await _context.VetAvailabilities
                    .AsNoTracking()
                    .Where(a => vetIds.Contains(a.VeterinarianId) && a.IsActive)
                    .OrderBy(a => a.DayOfWeek)
                    .ThenBy(a => a.StartTime)
                    .ToListAsync()
                : new List<VetAvailability>();

            var clinics = await _context.Clinics
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            var specializations = vets
                .Select(v => v.Specialization)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct()
                .OrderBy(s => s)
                .ToList();

            var availabilitiesByVet = availabilities
                .GroupBy(a => a.VeterinarianId)
                .ToDictionary(g => g.Key, g => g.ToList());

            return View(new VeterinariansIndexViewModel
            {
                Veterinarians = vets,
                Clinics = clinics,
                Specializations = specializations,
                SelectedClinicId = clinicId,
                SelectedSpecialization = specialization ?? string.Empty,
                SearchTerm = search ?? string.Empty,
                AvailabilitiesByVet = availabilitiesByVet
            });
        }

        // GET: /Veterinarians/Details/5
        [AllowAnonymous]
        public async Task<IActionResult> Details(int id)
        {
            var vet = await _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.Clinic)
                .Include(v => v.VeterinarianServices)
                    .ThenInclude(vs => vs.Service)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vet == null)
            {
                return NotFound();
            }

            var availabilities = await _context.VetAvailabilities
                .AsNoTracking()
                .Where(a => a.VeterinarianId == vet.Id)
                .OrderBy(a => a.DayOfWeek)
                .ThenBy(a => a.StartTime)
                .ToListAsync();

            return View(new VeterinarianDetailsViewModel
            {
                Veterinarian = vet,
                Availabilities = availabilities
            });
        }

        // GET: /Veterinarians/Create
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create()
        {
            var vm = new VeterinarianFormViewModel
            {
                IsActive = true
            };
            await PopulateFormLookupsAsync(vm);
            return View("Form", vm);
        }

        // POST: /Veterinarians/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create(VeterinarianFormViewModel vm)
        {
            if (vm.ClinicId.HasValue && !await _context.Clinics.AnyAsync(c => c.Id == vm.ClinicId.Value))
            {
                ModelState.AddModelError(nameof(vm.ClinicId), "Geçerli bir klinik seçiniz.");
            }

            if (!string.IsNullOrWhiteSpace(vm.UserId) &&
                !await _context.Users.AnyAsync(u => u.Id == vm.UserId))
            {
                ModelState.AddModelError(nameof(vm.UserId), "Seçilen kullanıcı hesabı bulunamadı.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateFormLookupsAsync(vm);
                return View("Form", vm);
            }

            string? assignedUserId = string.IsNullOrWhiteSpace(vm.UserId) ? null : vm.UserId.Trim();
            string? createdVetEmail = null;

            if (assignedUserId == null)
            {
                if (!await _roleManager.RoleExistsAsync("Veteriner"))
                {
                    await _roleManager.CreateAsync(new IdentityRole("Veteriner"));
                }

                var slug = string.Join(".", vm.FullName
                    .ToLowerInvariant()
                    .Replace("uzm. vet. hekim", "")
                    .Replace("vet. hekim", "")
                    .Replace("ı", "i").Replace("ğ", "g").Replace("ü", "u")
                    .Replace("ş", "s").Replace("ö", "o").Replace("ç", "c")
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(p => p.Length > 0));

                var basePrefix = string.IsNullOrWhiteSpace(slug) ? "hekim" : slug;
                var email = $"{basePrefix}@vetrhts.local";
                var counter = 1;

                while (await _userManager.FindByEmailAsync(email) != null)
                {
                    email = $"{basePrefix}{counter}@vetrhts.local";
                    counter++;
                }

                var vetUser = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    FullName = vm.FullName.Trim(),
                    EmailConfirmed = true
                };

                var userResult = await _userManager.CreateAsync(vetUser, "VetRhts123!");
                if (userResult.Succeeded)
                {
                    await _userManager.AddToRoleAsync(vetUser, "Veteriner");
                    assignedUserId = vetUser.Id;
                    createdVetEmail = email;
                }
            }

            var vet = new Veterinarian
            {
                FullName = vm.FullName.Trim(),
                Specialization = vm.Specialization.Trim(),
                Biography = string.IsNullOrWhiteSpace(vm.Biography) ? null : vm.Biography.Trim(),
                IsActive = vm.IsActive,
                ClinicId = vm.ClinicId!.Value,
                UserId = assignedUserId
            };

            _context.Veterinarians.Add(vet);
            await _context.SaveChangesAsync();

            var validServiceIds = await GetValidServiceIdsAsync(vm.SelectedServiceIds, vm.ClinicId.Value);
            foreach (var serviceId in validServiceIds)
            {
                _context.VeterinarianServices.Add(new VeterinarianService
                {
                    VeterinarianId = vet.Id,
                    ServiceId = serviceId
                });
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = createdVetEmail != null
                ? $"Veteriner hekim kaydı oluşturuldu. Giriş e-postası: {createdVetEmail} (Şifre: VetRhts123!)"
                : "Veteriner hekim kaydı oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id = vet.Id });
        }

        // GET: /Veterinarians/Edit/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id)
        {
            var vet = await _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.VeterinarianServices)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vet == null)
            {
                return NotFound();
            }

            var availabilities = await _context.VetAvailabilities
                .AsNoTracking()
                .Where(a => a.VeterinarianId == vet.Id)
                .OrderBy(a => a.DayOfWeek)
                .ThenBy(a => a.StartTime)
                .ToListAsync();

            var vm = new VeterinarianFormViewModel
            {
                Id = vet.Id,
                FullName = vet.FullName,
                Specialization = vet.Specialization,
                Biography = vet.Biography,
                IsActive = vet.IsActive,
                ClinicId = vet.ClinicId,
                UserId = vet.UserId,
                SelectedServiceIds = vet.VeterinarianServices.Select(vs => vs.ServiceId).ToList(),
                ExistingAvailabilities = availabilities
            };

            await PopulateFormLookupsAsync(vm);
            return View("Form", vm);
        }

        // POST: /Veterinarians/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id, VeterinarianFormViewModel vm)
        {
            if (id != vm.Id)
            {
                return BadRequest();
            }

            if (vm.ClinicId.HasValue && !await _context.Clinics.AnyAsync(c => c.Id == vm.ClinicId.Value))
            {
                ModelState.AddModelError(nameof(vm.ClinicId), "Geçerli bir klinik seçiniz.");
            }

            if (!string.IsNullOrWhiteSpace(vm.UserId) &&
                !await _context.Users.AnyAsync(u => u.Id == vm.UserId))
            {
                ModelState.AddModelError(nameof(vm.UserId), "Seçilen kullanıcı hesabı bulunamadı.");
            }

            var vet = await _context.Veterinarians
                .Include(v => v.VeterinarianServices)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vet == null)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                vm.ExistingAvailabilities = await _context.VetAvailabilities
                    .AsNoTracking()
                    .Where(a => a.VeterinarianId == id)
                    .OrderBy(a => a.DayOfWeek)
                    .ThenBy(a => a.StartTime)
                    .ToListAsync();
                await PopulateFormLookupsAsync(vm);
                return View("Form", vm);
            }

            vet.FullName = vm.FullName.Trim();
            vet.Specialization = vm.Specialization.Trim();
            vet.Biography = string.IsNullOrWhiteSpace(vm.Biography) ? null : vm.Biography.Trim();
            vet.IsActive = vm.IsActive;
            vet.ClinicId = vm.ClinicId!.Value;
            vet.UserId = string.IsNullOrWhiteSpace(vm.UserId) ? null : vm.UserId;

            var validServiceIds = await GetValidServiceIdsAsync(vm.SelectedServiceIds, vm.ClinicId.Value);
            _context.VeterinarianServices.RemoveRange(vet.VeterinarianServices);
            foreach (var serviceId in validServiceIds)
            {
                _context.VeterinarianServices.Add(new VeterinarianService
                {
                    VeterinarianId = vet.Id,
                    ServiceId = serviceId
                });
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Veteriner hekim bilgileri güncellendi.";
            return RedirectToAction(nameof(Details), new { id = vet.Id });
        }

        // POST: /Veterinarians/AddAvailability
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AddAvailability(
            int veterinarianId,
            DayOfWeek dayOfWeek,
            TimeOnly startTime,
            TimeOnly endTime)
        {
            if (!await _context.Veterinarians.AnyAsync(v => v.Id == veterinarianId))
            {
                return NotFound();
            }

            if (endTime <= startTime)
            {
                TempData["ErrorMessage"] = "Bitiş saati başlangıç saatinden sonra olmalıdır.";
                return RedirectToAction(nameof(Details), new { id = veterinarianId });
            }

            bool overlaps = await _context.VetAvailabilities.AnyAsync(a =>
                a.VeterinarianId == veterinarianId &&
                a.DayOfWeek == dayOfWeek &&
                a.IsActive &&
                startTime < a.EndTime &&
                endTime > a.StartTime);

            if (overlaps)
            {
                TempData["ErrorMessage"] = "Bu gün için çakışan bir müsaitlik saat aralığı zaten mevcut.";
                return RedirectToAction(nameof(Details), new { id = veterinarianId });
            }

            _context.VetAvailabilities.Add(new VetAvailability
            {
                VeterinarianId = veterinarianId,
                DayOfWeek = dayOfWeek,
                StartTime = startTime,
                EndTime = endTime,
                IsActive = true
            });

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Müsaitlik saati eklendi.";
            return RedirectToAction(nameof(Details), new { id = veterinarianId });
        }

        // POST: /Veterinarians/DeleteAvailability/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteAvailability(int id)
        {
            var slot = await _context.VetAvailabilities.FindAsync(id);
            if (slot == null)
            {
                return NotFound();
            }

            int vetId = slot.VeterinarianId;
            _context.VetAvailabilities.Remove(slot);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Müsaitlik saati silindi.";
            return RedirectToAction(nameof(Details), new { id = vetId });
        }

        // POST: /Veterinarians/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var vet = await _context.Veterinarians
                .Include(v => v.VeterinarianServices)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vet == null)
            {
                return NotFound();
            }

            bool hasAppointments = await _context.Appointments.AnyAsync(a => a.VeterinarianId == id);
            if (hasAppointments)
            {
                TempData["ErrorMessage"] = "Bu hekime ait randevu kayıtları bulunduğu için hekim silinemez. İsterseniz hekimi pasif duruma alabilirsiniz.";
                return RedirectToAction(nameof(Index));
            }

            var slots = await _context.VetAvailabilities
                .Where(a => a.VeterinarianId == id)
                .ToListAsync();
            if (slots.Count > 0)
            {
                _context.VetAvailabilities.RemoveRange(slots);
            }

            if (vet.VeterinarianServices.Count > 0)
            {
                _context.VeterinarianServices.RemoveRange(vet.VeterinarianServices);
            }

            _context.Veterinarians.Remove(vet);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Veteriner hekim kaydı silindi.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<List<int>> GetValidServiceIdsAsync(List<int>? requestedIds, int clinicId)
        {
            if (requestedIds == null || requestedIds.Count == 0)
            {
                return new List<int>();
            }

            var distinctIds = requestedIds.Distinct().ToList();
            return await _context.Services
                .AsNoTracking()
                .Where(s => s.ClinicId == clinicId && distinctIds.Contains(s.Id))
                .Select(s => s.Id)
                .ToListAsync();
        }

        private async Task PopulateFormLookupsAsync(VeterinarianFormViewModel vm)
        {
            var clinics = await _context.Clinics
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();
            vm.ClinicList = new SelectList(clinics, "Id", "Name", vm.ClinicId);

            vm.AllServices = await _context.Services
                .AsNoTracking()
                .Include(s => s.Clinic)
                .OrderBy(s => s.Name)
                .ToListAsync();

            var vetUsers = await _userManager.GetUsersInRoleAsync("Veteriner");
            var userItems = vetUsers
                .OrderBy(u => u.FullName ?? u.Email)
                .Select(u => new
                {
                    u.Id,
                    Label = string.IsNullOrWhiteSpace(u.FullName) ? u.Email : $"{u.FullName} ({u.Email})"
                })
                .ToList();

            vm.VetUserList = new SelectList(userItems, "Id", "Label", vm.UserId);
        }
    }
}