using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Controllers
{
    [Authorize(Roles = "Üye,Veteriner,Admin")]
    public class PetsController : Controller
    {
        private readonly VetKlinikDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;

        private static readonly string[] AllowedPhotoExtensions = [".jpg", ".jpeg", ".png", ".webp"];
        private const long MaxPhotoBytes = 2 * 1024 * 1024;

        public PetsController(
            VetKlinikDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env)
        {
            _context = context;
            _userManager = userManager;
            _env = env;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");

            var query = _context.Pets
                .AsNoTracking()
                .Include(p => p.Owner)
                .AsQueryable();

            if (!isStaff)
            {
                query = query.Where(p => p.OwnerId == userId);
            }

            var pets = await query
                .OrderBy(p => p.Name)
                .ToListAsync();

            return View(new PetsIndexViewModel
            {
                Pets = pets,
                IsStaff = isStaff
            });
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View("PetForm", new PetFormViewModel
            {
                BirthDate = DateOnly.FromDateTime(DateTime.Today.AddYears(-1))
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PetFormViewModel vm, IFormFile? photoFile)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            var (photoOk, savedPath, photoError) = await TrySavePhotoAsync(photoFile);
            if (!photoOk)
                ModelState.AddModelError(nameof(PetFormViewModel.PhotoPath), photoError!);

            if (!ModelState.IsValid)
            {
                DeletePhotoFile(savedPath);
                return View("PetForm", vm);
            }

            var pet = new Pet
            {
                OwnerId = userId,
                Name = vm.Name.Trim(),
                Species = vm.Species.Trim(),
                Breed = string.IsNullOrWhiteSpace(vm.Breed) ? null : vm.Breed.Trim(),
                BirthDate = vm.BirthDate,
                WeightKg = vm.WeightKg,
                MicrochipNumber = string.IsNullOrWhiteSpace(vm.MicrochipNumber) ? null : vm.MicrochipNumber.Trim(),
                Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim(),
                PhotoPath = savedPath
            };

            _context.Pets.Add(pet);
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

            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");
            var pet = await _context.Pets
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id && (isStaff || p.OwnerId == userId));

            if (pet == null)
                return NotFound();

            var vm = new PetFormViewModel
            {
                Id = pet.Id,
                Name = pet.Name,
                Species = pet.Species,
                Breed = pet.Breed,
                BirthDate = pet.BirthDate,
                WeightKg = pet.WeightKg,
                PhotoPath = pet.PhotoPath,
                MicrochipNumber = pet.MicrochipNumber,
                Notes = pet.Notes
            };

            return View("PetForm", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, PetFormViewModel vm, IFormFile? photoFile, bool removePhoto = false)
        {
            if (id != vm.Id)
                return BadRequest();

            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return Challenge();

            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");
            var existingPet = await _context.Pets
                .FirstOrDefaultAsync(p => p.Id == id && (isStaff || p.OwnerId == userId));

            if (existingPet == null)
                return NotFound();

            var (photoOk, savedPath, photoError) = await TrySavePhotoAsync(photoFile);
            if (!photoOk)
                ModelState.AddModelError(nameof(PetFormViewModel.PhotoPath), photoError!);

            if (!ModelState.IsValid)
            {
                DeletePhotoFile(savedPath);
                vm.PhotoPath = existingPet.PhotoPath;
                return View("PetForm", vm);
            }

            existingPet.Name = vm.Name.Trim();
            existingPet.Species = vm.Species.Trim();
            existingPet.Breed = string.IsNullOrWhiteSpace(vm.Breed) ? null : vm.Breed.Trim();
            existingPet.BirthDate = vm.BirthDate;
            existingPet.WeightKg = vm.WeightKg;
            existingPet.MicrochipNumber = string.IsNullOrWhiteSpace(vm.MicrochipNumber) ? null : vm.MicrochipNumber.Trim();
            existingPet.Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim();

            if (savedPath != null)
            {
                DeletePhotoFile(existingPet.PhotoPath);
                existingPet.PhotoPath = savedPath;
            }
            else if (removePhoto && !string.IsNullOrWhiteSpace(existingPet.PhotoPath))
            {
                DeletePhotoFile(existingPet.PhotoPath);
                existingPet.PhotoPath = null;
            }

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

            bool isStaff = User.IsInRole("Admin") || User.IsInRole("Veteriner");
            var pet = await _context.Pets
                .FirstOrDefaultAsync(p => p.Id == id && (isStaff || p.OwnerId == userId));

            if (pet == null)
                return NotFound();

            bool hasAppointments = await _context.Appointments
                .AnyAsync(a => a.PetId == id);

            if (hasAppointments)
            {
                TempData["ErrorMessage"] = "Bu evcil hayvana ait randevu kayıtları bulunduğu için silinemez.";
                return RedirectToAction(nameof(Index));
            }

            var vaccines = await _context.VaccineRecords
                .Where(v => v.PetId == id)
                .ToListAsync();
            if (vaccines.Count > 0)
            {
                _context.VaccineRecords.RemoveRange(vaccines);
            }

            var oldPhotoPath = pet.PhotoPath;
            _context.Pets.Remove(pet);
            await _context.SaveChangesAsync();
            DeletePhotoFile(oldPhotoPath);

            TempData["SuccessMessage"] = "Evcil hayvan kaydı silindi.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<(bool Ok, string? RelativePath, string? ErrorMessage)> TrySavePhotoAsync(IFormFile? photoFile)
        {
            if (photoFile == null || photoFile.Length == 0)
                return (true, null, null);

            if (photoFile.Length > MaxPhotoBytes)
                return (false, null, "Fotoğraf boyutu en fazla 2 MB olabilir.");

            var ext = Path.GetExtension(photoFile.FileName).ToLowerInvariant();
            if (!AllowedPhotoExtensions.Contains(ext))
                return (false, null, "Yalnızca JPG, PNG veya WebP formatında fotoğraf yüklenebilir.");

            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "pets");
            Directory.CreateDirectory(uploadsFolder);

            var fileName = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(uploadsFolder, fileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await photoFile.CopyToAsync(stream);

            return (true, $"/uploads/pets/{fileName}", null);
        }

        private void DeletePhotoFile(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return;

            var uploadsRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads", "pets"));
            var trimmed = relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, trimmed));

            if (fullPath.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }
    }
}