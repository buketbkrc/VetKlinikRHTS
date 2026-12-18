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
    public class VaccinationsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly VaccineService _vaccineService;

        public VaccinationsController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager,
            VaccineService vaccineService)
        {
            _context = context;
            _userManager = userManager;
            _vaccineService = vaccineService;
        }

        // GET: Vaccinations
        public async Task<IActionResult> Index(int? petId, string? filter)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Challenge();

            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");
            var list = await _vaccineService.GetVaccinesAsync(user.Id, isStaff, petId, filter);
            var renewedIds = string.IsNullOrEmpty(filter)
                ? VaccineService.GetRenewedRecordIds(list)
                : new HashSet<int>();
            var activeAppointmentsByPet = await _vaccineService.GetActiveVaccineAppointmentsAsync(list.Select(v => v.PetId));

            var today = DateOnly.FromDateTime(DateTime.Today);
            var threshold = today.AddDays(30);

            var petQuery = _context.Pets.AsNoTracking().AsQueryable();
            if (!isStaff)
            {
                petQuery = petQuery.Where(p => p.OwnerId == user.Id);
            }

            var pets = await petQuery
                .OrderBy(p => p.Name)
                .Select(p => new SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = isStaff && p.Owner != null
                        ? $"{p.Name} ({p.Species} - {p.Owner.FullName})"
                        : $"{p.Name} ({p.Species})",
                    Selected = petId.HasValue && p.Id == petId.Value
                })
                .ToListAsync();

            var vm = new VaccinationIndexViewModel
            {
                Records = list,
                Pets = pets,
                SelectedPetId = petId,
                Filter = filter ?? string.Empty,
                IsStaff = isStaff,
                IsMember = User.IsInRole("Üye"),
                Today = today,
                Threshold = threshold,
                RenewedIds = renewedIds,
                ActiveAppointmentsByPet = activeAppointmentsByPet
            };

            return View(vm);
        }

        // GET: Vaccinations/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Challenge();

            var record = await _context.VaccineRecords
                .AsNoTracking()
                .Include(v => v.Pet)
                    .ThenInclude(p => p!.Owner)
                .FirstOrDefaultAsync(v => v.Id == id.Value);

            if (record == null)
                return NotFound();

            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");
            if (!isStaff && record.Pet?.OwnerId != user.Id)
                return Forbid();

            var today = DateOnly.FromDateTime(DateTime.Today);
            return View(new VaccinationDetailsViewModel
            {
                Record = record,
                IsStaff = isStaff,
                Today = today,
                Threshold = today.AddDays(30)
            });
        }

        // GET: Vaccinations/Create
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Create(int? petId)
        {
            var vm = new VaccineFormViewModel
            {
                AdministeredDate = DateOnly.FromDateTime(DateTime.Today),
                PetId = petId,
                Pets = await GetPetsSelectListAsync(petId)
            };

            return View("VaccineForm", vm);
        }

        // POST: Vaccinations/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Create(VaccineFormViewModel vm)
        {
            if (vm.PetId.HasValue && !await _context.Pets.AnyAsync(p => p.Id == vm.PetId.Value))
            {
                ModelState.AddModelError(nameof(VaccineFormViewModel.PetId), "Geçerli bir hasta seçiniz.");
            }

            if (!ModelState.IsValid)
            {
                vm.Pets = await GetPetsSelectListAsync(vm.PetId);
                return View("VaccineForm", vm);
            }

            var record = new VaccineRecord
            {
                PetId = vm.PetId!.Value,
                VaccineName = vm.VaccineName.Trim(),
                AdministeredDate = vm.AdministeredDate!.Value,
                NextDueDate = vm.NextDueDate,
                BatchNumber = string.IsNullOrWhiteSpace(vm.BatchNumber) ? null : vm.BatchNumber.Trim(),
                Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim()
            };

            _context.VaccineRecords.Add(record);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Aşı kaydı başarıyla eklendi.";
            return RedirectToAction(nameof(Index), new { petId = record.PetId });
        }

        // GET: Vaccinations/Edit/5
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var record = await _context.VaccineRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == id.Value);

            if (record == null)
                return NotFound();

            var vm = new VaccineFormViewModel
            {
                Id = record.Id,
                PetId = record.PetId,
                VaccineName = record.VaccineName,
                AdministeredDate = record.AdministeredDate,
                NextDueDate = record.NextDueDate,
                BatchNumber = record.BatchNumber,
                Notes = record.Notes,
                Pets = await GetPetsSelectListAsync(record.PetId)
            };

            return View("VaccineForm", vm);
        }

        // POST: Vaccinations/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Edit(int id, VaccineFormViewModel vm)
        {
            if (id != vm.Id)
                return BadRequest();

            if (vm.PetId.HasValue && !await _context.Pets.AnyAsync(p => p.Id == vm.PetId.Value))
            {
                ModelState.AddModelError(nameof(VaccineFormViewModel.PetId), "Geçerli bir hasta seçiniz.");
            }

            if (!ModelState.IsValid)
            {
                vm.Pets = await GetPetsSelectListAsync(vm.PetId);
                return View("VaccineForm", vm);
            }

            var record = await _context.VaccineRecords.FindAsync(id);
            if (record == null)
                return NotFound();

            record.PetId = vm.PetId!.Value;
            record.VaccineName = vm.VaccineName.Trim();
            record.AdministeredDate = vm.AdministeredDate!.Value;
            record.NextDueDate = vm.NextDueDate;
            record.BatchNumber = string.IsNullOrWhiteSpace(vm.BatchNumber) ? null : vm.BatchNumber.Trim();
            record.Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim();

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Aşı kaydı güncellendi.";
            return RedirectToAction(nameof(Index), new { petId = record.PetId });
        }

        // POST: Vaccinations/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Delete(int id)
        {
            var record = await _context.VaccineRecords.FindAsync(id);
            if (record == null)
                return NotFound();

            int petId = record.PetId;
            _context.VaccineRecords.Remove(record);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Aşı kaydı silindi.";
            return RedirectToAction(nameof(Index), new { petId });
        }

        private async Task<List<SelectListItem>> GetPetsSelectListAsync(int? selectedPetId)
        {
            return await _context.Pets
                .AsNoTracking()
                .Include(p => p.Owner)
                .OrderBy(p => p.Name)
                .Select(p => new SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = p.Owner != null
                        ? $"{p.Name} ({p.Species} - {p.Owner.FullName})"
                        : $"{p.Name} ({p.Species})",
                    Selected = selectedPetId.HasValue && p.Id == selectedPetId.Value
                })
                .ToListAsync();
        }
    }
}