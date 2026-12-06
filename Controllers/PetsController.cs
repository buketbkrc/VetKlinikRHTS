using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers
{
    [Authorize(Roles = "Üye")]
    public class PetsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PetsController(VetKlinikDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            var pets = await _context.Pets
                .AsNoTracking()
                .Where(p => p.OwnerId == userId)
                .OrderBy(p => p.Name)
                .ToListAsync();

            return View(pets);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View("PetForm", new Pet
            {
                BirthDate = DateOnly.FromDateTime(DateTime.Today.AddYears(-1))
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Pet model)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            model.OwnerId = userId;
            ModelState.Remove(nameof(Pet.OwnerId));

            if (!ModelState.IsValid)
                return View("PetForm", model);

            _context.Pets.Add(model);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Evcil hayvan kaydı eklendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            var pet = await _context.Pets
                .FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == userId);

            if (pet == null)
                return NotFound();

            return View("PetForm", pet);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Pet model)
        {
            if (id != model.Id)
                return BadRequest();

            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            var existingPet = await _context.Pets
                .FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == userId);

            if (existingPet == null)
                return NotFound();

            model.OwnerId = userId;
            ModelState.Remove(nameof(Pet.OwnerId));

            if (!ModelState.IsValid)
                return View("PetForm", model);

            existingPet.Name = model.Name;
            existingPet.Species = model.Species;
            existingPet.Breed = model.Breed;
            existingPet.BirthDate = model.BirthDate;
            existingPet.WeightKg = model.WeightKg;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Evcil hayvan bilgileri güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            var pet = await _context.Pets
                .FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == userId);

            if (pet == null)
                return NotFound();

            bool hasAppointments = await _context.Appointments
                .AnyAsync(a => a.PetId == id);

            if (hasAppointments)
            {
                TempData["ErrorMessage"] = "Bu evcil hayvana ait randevu kayıtları bulunduğu için silinemez.";
                return RedirectToAction(nameof(Index));
            }

            _context.Pets.Remove(pet);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Evcil hayvan kaydı silindi.";
            return RedirectToAction(nameof(Index));
        }
    }
}