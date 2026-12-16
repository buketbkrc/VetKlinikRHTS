using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Data
{
    public static class SeedData
    {
        public static readonly string[] Roles = ["Admin", "Veteriner", "Üye"];

        public static async Task InitializeAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var context = services.GetRequiredService<VetKlinikDbContext>();

            // 1. Roller yoksa oluştur
            foreach (var role in Roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 2. Varsayılan Admin ve örnek Üye hesapları
            var adminEmail = "ogrencinumarasi@sakarya.edu.tr";
            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = "Sistem Yöneticisi",
                    EmailConfirmed = true
                };

                var adminResult = await userManager.CreateAsync(adminUser, "sau");
                if (adminResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }

            var memberEmail = "uye@vetrhts.local";
            var memberUser = await userManager.FindByEmailAsync(memberEmail);
            if (memberUser == null)
            {
                memberUser = new ApplicationUser
                {
                    UserName = memberEmail,
                    Email = memberEmail,
                    FullName = "Örnek Hasta Sahibi",
                    EmailConfirmed = true
                };

                var memberResult = await userManager.CreateAsync(memberUser, "VetRhts123!");
                if (memberResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(memberUser, "Üye");
                }
            }

            // 3. Klinikler
            var clinic = await context.Clinics.FirstOrDefaultAsync(c => c.Name == "VetRHTS Merkez Kliniği");
            if (clinic == null)
            {
                clinic = new Clinic
                {
                    Name = "VetRHTS Merkez Kliniği",
                    Address = "Atatürk Cad. No: 42, Merkez",
                    PhoneNumber = "0264 000 00 00",
                    WorkingHours = "Pzt-Cmt 09:00 - 19:00"
                };
                context.Clinics.Add(clinic);
                await context.SaveChangesAsync();
            }

            var secondClinic = await context.Clinics.FirstOrDefaultAsync(c => c.Name == "VetRHTS Serdivan Şubesi");
            if (secondClinic == null)
            {
                secondClinic = new Clinic
                {
                    Name = "VetRHTS Serdivan Şubesi",
                    Address = "Bağlar Cad. No: 18, Serdivan",
                    PhoneNumber = "0264 000 00 01",
                    WorkingHours = "Hafta İçi 09:00 - 18:00"
                };
                context.Clinics.Add(secondClinic);
                await context.SaveChangesAsync();
            }

            // 4. Hizmetler
            var existingServices = await context.Services.ToListAsync();
            Service EnsureService(int clinicId, string name, string description, int durationMinutes, decimal price)
            {
                var found = existingServices.FirstOrDefault(s => s.Name == name && s.ClinicId == clinicId);
                if (found != null)
                {
                    return found;
                }

                var created = new Service
                {
                    Name = name,
                    Description = description,
                    DurationMinutes = durationMinutes,
                    Price = price,
                    ClinicId = clinicId
                };
                context.Services.Add(created);
                existingServices.Add(created);
                return created;
            }

            var checkupService = EnsureService(clinic.Id, "Genel Muayene", "Temel klinik muayene ve genel sağlık kontrolü", 30, 750m);
            var vaccineService = EnsureService(clinic.Id, "Aşı Uygulaması", "Koruyucu aşı uygulaması, kayıt ve doz takibi", 20, 600m);
            var neuteringService = EnsureService(clinic.Id, "Kısırlaştırma", "Operasyon öncesi değerlendirme ve kısırlaştırma uygulaması", 60, 3500m);
            var dentalService = EnsureService(clinic.Id, "Diş Temizliği", "Tartar temizliği ve ağız-diş sağlığı bakımı", 45, 1600m);
            var groomingService = EnsureService(clinic.Id, "Tıraş ve Bakım", "Hijyenik tıraş, tüy bakımı ve tırnak kesimi", 40, 950m);
            _ = EnsureService(secondClinic.Id, "Klinik Danışmanlık", "Şube bazlı ön değerlendirme ve danışmanlık hizmeti", 25, 500m);

            await context.SaveChangesAsync();

            // 5. Veteriner Hekimler
            var existingVets = await context.Veterinarians.ToListAsync();

            static string ToVetEmail(string fullName)
            {
                var slug = string.Join(".", fullName
                    .ToLowerInvariant()
                    .Replace("uzm. vet. hekim", "")
                    .Replace("vet. hekim", "")
                    .Replace("ı", "i").Replace("ğ", "g").Replace("ü", "u")
                    .Replace("ş", "s").Replace("ö", "o").Replace("ç", "c")
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(p => p.Length > 0));

                return $"{(string.IsNullOrWhiteSpace(slug) ? "hekim" : slug)}@vetrhts.local";
            }

            async Task<string?> EnsureVetUserIdAsync(string fullName, string? existingUserId)
            {
                if (!string.IsNullOrWhiteSpace(existingUserId))
                    return existingUserId;

                var email = ToVetEmail(fullName);
                var vetUser = await userManager.FindByEmailAsync(email);
                if (vetUser == null)
                {
                    vetUser = new ApplicationUser
                    {
                        UserName = email,
                        Email = email,
                        FullName = fullName,
                        EmailConfirmed = true
                    };

                    var result = await userManager.CreateAsync(vetUser, "VetRhts123!");
                    if (!result.Succeeded)
                        return null;
                }

                if (!await userManager.IsInRoleAsync(vetUser, "Veteriner"))
                    await userManager.AddToRoleAsync(vetUser, "Veteriner");

                return vetUser.Id;
            }

            async Task<Veterinarian> EnsureVetAsync(string fullName, string specialization, string biography, int clinicId)
            {
                var found = existingVets.FirstOrDefault(v => v.FullName == fullName);
                var userId = await EnsureVetUserIdAsync(fullName, found?.UserId);

                if (found != null)
                {
                    found.Specialization = specialization;
                    found.Biography = biography;
                    found.ClinicId = clinicId;
                    found.UserId = userId;
                    return found;
                }

                var created = new Veterinarian
                {
                    FullName = fullName,
                    Specialization = specialization,
                    Biography = biography,
                    IsActive = true,
                    ClinicId = clinicId,
                    UserId = userId
                };
                context.Veterinarians.Add(created);
                existingVets.Add(created);
                return created;
            }

            var vet1 = await EnsureVetAsync("Uzm. Vet. Hekim Ahmet Kaya", "Cerrahi", "Cerrahi müdahaleler, kısırlaştırma ve yumuşak doku operasyonları.", clinic.Id);
            var vet2 = await EnsureVetAsync("Uzm. Vet. Hekim Zeynep Demir", "Küçük Hayvan", "Kedi ve köpeklerde muayene, aşı takibi, diş temizliği ve koruyucu hekimlik.", clinic.Id);
            var vet3 = await EnsureVetAsync("Uzm. Vet. Hekim Mert Yılmaz", "Dermatoloji", "Deri ve tüy sağlığı muayeneleri ile tıraş ve bakım uygulamaları.", clinic.Id);

            // 6. Hekim - Hizmet eşleşmeleri
            var existingLinks = await context.VeterinarianServices.ToListAsync();
            var desiredPairs = new[]
            {
                (vet1.Id, checkupService.Id),
                (vet1.Id, neuteringService.Id),
                (vet2.Id, checkupService.Id),
                (vet2.Id, vaccineService.Id),
                (vet2.Id, dentalService.Id),
                (vet3.Id, checkupService.Id),
                (vet3.Id, groomingService.Id)
            };

            foreach (var (vetId, serviceId) in desiredPairs)
            {
                if (!existingLinks.Any(vs => vs.VeterinarianId == vetId && vs.ServiceId == serviceId))
                {
                    context.VeterinarianServices.Add(new VeterinarianService
                    {
                        VeterinarianId = vetId,
                        ServiceId = serviceId
                    });
                }
            }

            // 7. Hekim Müsaitlik Saatleri
            var existingSlots = await context.VetAvailabilities.ToListAsync();
            var desiredSlots = new[]
            {
                (vet1.Id, DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(17, 0)),
                (vet1.Id, DayOfWeek.Wednesday, new TimeOnly(9, 0), new TimeOnly(17, 0)),
                (vet2.Id, DayOfWeek.Tuesday, new TimeOnly(9, 30), new TimeOnly(18, 0)),
                (vet2.Id, DayOfWeek.Thursday, new TimeOnly(9, 30), new TimeOnly(18, 0)),
                (vet3.Id, DayOfWeek.Friday, new TimeOnly(10, 0), new TimeOnly(18, 0))
            };

            foreach (var (vetId, day, start, end) in desiredSlots)
            {
                if (!existingSlots.Any(s => s.VeterinarianId == vetId && s.DayOfWeek == day && s.StartTime == start))
                {
                    context.VetAvailabilities.Add(new VetAvailability
                    {
                        VeterinarianId = vetId,
                        DayOfWeek = day,
                        StartTime = start,
                        EndTime = end,
                        IsActive = true
                    });
                }
            }

            await context.SaveChangesAsync();

            // 8. Örnek Hasta, Randevular ve Aşı Kayıtları
            var owner = memberUser ?? adminUser;
            if (owner != null)
            {
                var pet = await context.Pets.FirstOrDefaultAsync(p => p.Name == "Pamuk");
                if (pet == null)
                {
                    pet = new Pet
                    {
                        Name = "Pamuk",
                        Species = "Kedi",
                        Breed = "Tekir",
                        BirthDate = new DateOnly(2024, 5, 10),
                        WeightKg = 4.2m,
                        MicrochipNumber = "900118000542310",
                        Notes = "Yıllık aşı takibi devam ediyor.",
                        OwnerId = owner.Id
                    };
                    context.Pets.Add(pet);
                    await context.SaveChangesAsync();
                }

                static DateTime NextWeekday(DayOfWeek day)
                {
                    var date = DateTime.Today.AddDays(1);
                    while (date.DayOfWeek != day)
                        date = date.AddDays(1);
                    return date;
                }

                if (!await context.Appointments.AnyAsync())
                {
                    var nextMonday = NextWeekday(DayOfWeek.Monday);
                    var nextTuesday = NextWeekday(DayOfWeek.Tuesday);

                    context.Appointments.AddRange(
                        new Appointment
                        {
                            AppointmentDateTime = DateTime.Today.AddDays(-2).AddHours(10),
                            Status = AppointmentStatus.Completed,
                            Notes = "Yıllık kontrol ve aşı",
                            ExaminationNote = "Genel sağlık durumu iyi, karma aşı uygulandı.",
                            PetId = pet.Id,
                            VeterinarianId = vet2.Id,
                            ServiceId = vaccineService.Id
                        },
                        new Appointment
                        {
                            AppointmentDateTime = nextMonday.AddHours(10),
                            Status = AppointmentStatus.Confirmed,
                            Notes = "Operasyon öncesi genel değerlendirme",
                            PetId = pet.Id,
                            VeterinarianId = vet1.Id,
                            ServiceId = checkupService.Id
                        },
                        new Appointment
                        {
                            AppointmentDateTime = nextTuesday.AddHours(11),
                            Status = AppointmentStatus.Pending,
                            Notes = "Diş kontrolü talebi",
                            PetId = pet.Id,
                            VeterinarianId = vet2.Id,
                            ServiceId = dentalService.Id
                        }
                    );

                    await context.SaveChangesAsync();
                }

                if (!await context.VaccineRecords.AnyAsync())
                {
                    var today = DateOnly.FromDateTime(DateTime.Today);
                    context.VaccineRecords.AddRange(
                        new VaccineRecord
                        {
                            PetId = pet.Id,
                            VaccineName = "Karma Aşı",
                            AdministeredDate = today.AddMonths(-11),
                            NextDueDate = today.AddDays(14),
                            BatchNumber = "LOT-2026-KM1",
                            Notes = "Tekrar dozu yaklaşıyor."
                        },
                        new VaccineRecord
                        {
                            PetId = pet.Id,
                            VaccineName = "Kuduz Aşısı",
                            AdministeredDate = today.AddMonths(-13),
                            NextDueDate = today.AddDays(-10),
                            BatchNumber = "LOT-2025-KD4",
                            Notes = "Hatırlatma dozu gecikmiş."
                        },
                        new VaccineRecord
                        {
                            PetId = pet.Id,
                            VaccineName = "İç-Dış Parazit",
                            AdministeredDate = today.AddDays(-20),
                            NextDueDate = today.AddDays(70),
                            BatchNumber = "LOT-2026-PR9",
                            Notes = "Sorunsuz uygulandı."
                        }
                    );

                    await context.SaveChangesAsync();
                }
            }
        }
    }
}