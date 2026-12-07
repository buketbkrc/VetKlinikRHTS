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
    public class VaccinationsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public VaccinationsController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Vaccinations
        public async Task<IActionResult> Index(int? petId, string? filter)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Challenge();

            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            var query = _context.VaccineRecords
                .AsNoTracking()
                .Include(v => v.Pet)
                    .ThenInclude(p => p!.Owner)
                .AsQueryable();

            if (!isStaff)
            {
                query = query.Where(v => v.Pet != null && v.Pet.OwnerId == user.Id);
            }

            if (petId.HasValue)
            {
                query = query.Where(v => v.PetId == petId.Value);
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            var threshold = today.AddDays(30);

            if (filter == "overdue")
            {
                query = query.Where(v => v.NextDueDate.HasValue && v.NextDueDate.Value < today);
            }
            else if (filter == "upcoming")
            {
                query = query.Where(v => v.NextDueDate.HasValue && v.NextDueDate.Value >= today && v.NextDueDate.Value <= threshold);
            }

            var list = await query
                .OrderByDescending(v => v.AdministeredDate)
                .ThenByDescending(v => v.Id)
                .ToListAsync();

            var petQuery = _context.Pets.AsNoTracking().AsQueryable();
            if (!isStaff)
            {
                petQuery = petQuery.Where(p => p.OwnerId == user.Id);
            }

            ViewBag.Pets = await petQuery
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

            ViewBag.SelectedPetId = petId;
            ViewBag.Filter = filter;
            ViewBag.IsStaff = isStaff;
            ViewBag.Today = today;
            ViewBag.Threshold = threshold;

            return View(list);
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

            ViewBag.Today = DateOnly.FromDateTime(DateTime.Today);
            return View(record);
        }

        // GET: Vaccinations/Create
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Create(int? petId)
        {
            var model = new VaccineRecord
            {
                AdministeredDate = DateOnly.FromDateTime(DateTime.Today),
                PetId = petId ?? 0
            };

            await PopulatePetsDropdownAsync(model.PetId);
            return View("VaccineForm", model);
        }

        // POST: Vaccinations/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Create(VaccineRecord model)
        {
            ValidateDates(model);

            if (!ModelState.IsValid)
            {
                await PopulatePetsDropdownAsync(model.PetId);
                return View("VaccineForm", model);
            }

            _context.VaccineRecords.Add(model);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Aşı kaydı başarıyla eklendi.";
            return RedirectToAction(nameof(Index), new { petId = model.PetId });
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

            await PopulatePetsDropdownAsync(record.PetId);
            return View("VaccineForm", record);
        }

        // POST: Vaccinations/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Veteriner")]
        public async Task<IActionResult> Edit(int id, VaccineRecord model)
        {
            if (id != model.Id)
                return NotFound();

            ValidateDates(model);

            if (!ModelState.IsValid)
            {
                await PopulatePetsDropdownAsync(model.PetId);
                return View("VaccineForm", model);
            }

            try
            {
                _context.Update(model);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                bool exists = await _context.VaccineRecords.AnyAsync(v => v.Id == model.Id);
                if (!exists)
                    return NotFound();
                throw;
            }

            TempData["SuccessMessage"] = "Aşı kaydı güncellendi.";
            return RedirectToAction(nameof(Index), new { petId = model.PetId });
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

        private void ValidateDates(VaccineRecord model)
        {
            if (model.NextDueDate.HasValue && model.NextDueDate.Value < model.AdministeredDate)
            {
                ModelState.AddModelError(
                    nameof(model.NextDueDate),
                    "Sonraki doz tarihi uygulama tarihinden önce olamaz.");
            }
        }

        private async Task PopulatePetsDropdownAsync(int? selectedPetId)
        {
            var pets = await _context.Pets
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

            ViewBag.Pets = pets;
        }
    }
}