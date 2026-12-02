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

            // 2. Varsayılan Admin hesabı yoksa oluştur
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

                var result = await userManager.CreateAsync(adminUser, "sau");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }

            // 3. Örnek Klinik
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

            // 4. Örnek Hizmetler
            var checkupService = await context.Services.FirstOrDefaultAsync(s => s.Name == "Genel Muayene" && s.ClinicId == clinic.Id);
            if (checkupService == null)
            {
                checkupService = new Service
                {
                    Name = "Genel Muayene",
                    Description = "Temel klinik muayene ve sağlık kontrolü",
                    DurationMinutes = 30,
                    Price = 750m,
                    ClinicId = clinic.Id
                };
                context.Services.Add(checkupService);
            }

            var vaccineService = await context.Services.FirstOrDefaultAsync(s => s.Name == "Aşı Uygulaması" && s.ClinicId == clinic.Id);
            if (vaccineService == null)
            {
                vaccineService = new Service
                {
                    Name = "Aşı Uygulaması",
                    Description = "Koruyucu aşı uygulaması ve kayıt işlemi",
                    DurationMinutes = 20,
                    Price = 600m,
                    ClinicId = clinic.Id
                };
                context.Services.Add(vaccineService);
            }

            await context.SaveChangesAsync();

            // 5. İki Veteriner Hekim (1 randevu vs. 3 randevu)
            var vet1 = await context.Veterinarians.FirstOrDefaultAsync(v => v.FullName == "Uzm. Vet. Hekim Ahmet Kaya");
            if (vet1 == null)
            {
                vet1 = new Veterinarian
                {
                    FullName = "Uzm. Vet. Hekim Ahmet Kaya",
                    Specialization = "Cerrahi",
                    Biography = "Yumuşak doku ve ortopedik operasyonlar.",
                    IsActive = true,
                    ClinicId = clinic.Id
                };
                context.Veterinarians.Add(vet1);
            }

            var vet2 = await context.Veterinarians.FirstOrDefaultAsync(v => v.FullName == "Uzm. Vet. Hekim Zeynep Demir");
            if (vet2 == null)
            {
                vet2 = new Veterinarian
                {
                    FullName = "Uzm. Vet. Hekim Zeynep Demir",
                    Specialization = "İç Hastalıkları",
                    Biography = "Dahili muayene, aşı takibi ve koruyucu hekimlik.",
                    IsActive = true,
                    ClinicId = clinic.Id
                };
                context.Veterinarians.Add(vet2);
            }

            await context.SaveChangesAsync();

            // 6. Hekim - Hizmet eşleşmeleri
            var links = new[]
            {
                new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = checkupService.Id },
                new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = checkupService.Id },
                new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = vaccineService.Id }
            };

            foreach (var link in links)
            {
                bool exists = await context.VeterinarianServices
                    .AnyAsync(vs => vs.VeterinarianId == link.VeterinarianId && vs.ServiceId == link.ServiceId);
                if (!exists)
                {
                    context.VeterinarianServices.Add(link);
                }
            }

            // 7. Örnek Hasta (sahibi adminUser veya yeni üye)
            var owner = adminUser ?? await context.Users.FirstOrDefaultAsync();
            if (owner != null)
            {
                var pet = await context.Pets.FirstOrDefaultAsync(p => p.Name == "Pamuk" && p.OwnerId == owner.Id);
                if (pet == null)
                {
                    pet = new Pet
                    {
                        Name = "Pamuk",
                        Species = "Kedi",
                        Breed = "Tekir",
                        BirthDate = new DateOnly(2024, 5, 10),
                        WeightKg = 4.2m,
                        OwnerId = owner.Id
                    };
                    context.Pets.Add(pet);
                    await context.SaveChangesAsync();
                }

                // 8. Randevular: vet1 -> 1 randevu, vet2 -> 3 randevu
                if (!await context.Appointments.AnyAsync())
                {
                    var baseDate = DateTime.Today.AddDays(1);

                    context.Appointments.AddRange(
                        new Appointment
                        {
                            AppointmentDateTime = baseDate.AddHours(10),
                            Status = AppointmentStatus.Confirmed,
                            Notes = "Ameliyat öncesi kontrol muayenesi",
                            PetId = pet.Id,
                            VeterinarianId = vet1.Id,
                            ServiceId = checkupService.Id
                        },
                        new Appointment
                        {
                            AppointmentDateTime = baseDate.AddHours(9),
                            Status = AppointmentStatus.Completed,
                            Notes = "Karma aşı tamamlandı",
                            PetId = pet.Id,
                            VeterinarianId = vet2.Id,
                            ServiceId = vaccineService.Id
                        },
                        new Appointment
                        {
                            AppointmentDateTime = baseDate.AddHours(11),
                            Status = AppointmentStatus.Confirmed,
                            Notes = "Genel sağlık kontrolü",
                            PetId = pet.Id,
                            VeterinarianId = vet2.Id,
                            ServiceId = checkupService.Id
                        },
                        new Appointment
                        {
                            AppointmentDateTime = baseDate.AddHours(14),
                            Status = AppointmentStatus.Pending,
                            Notes = "Kuduz aşısı randevusu",
                            PetId = pet.Id,
                            VeterinarianId = vet2.Id,
                            ServiceId = vaccineService.Id
                        }
                    );

                    await context.SaveChangesAsync();
                }
            }
        }
    }
}