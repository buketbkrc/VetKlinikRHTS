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

            // 4. Örnek Hizmetler (Muayene, Aşı, Kısırlaştırma, Diş Temizliği, Tıraş ve Bakım)
            async Task<Service> EnsureServiceAsync(string name, string description, int durationMinutes, decimal price)
            {
                var existing = await context.Services.FirstOrDefaultAsync(s => s.Name == name && s.ClinicId == clinic.Id);
                if (existing != null)
                {
                    return existing;
                }

                var created = new Service
                {
                    Name = name,
                    Description = description,
                    DurationMinutes = durationMinutes,
                    Price = price,
                    ClinicId = clinic.Id
                };
                context.Services.Add(created);
                return created;
            }

            var checkupService = await EnsureServiceAsync(
                "Genel Muayene",
                "Temel klinik muayene ve genel sağlık kontrolü",
                30,
                750m);

            var vaccineService = await EnsureServiceAsync(
                "Aşı Uygulaması",
                "Koruyucu aşı uygulaması, kayıt ve doz takibi",
                20,
                600m);

            var neuteringService = await EnsureServiceAsync(
                "Kısırlaştırma",
                "Operasyon öncesi değerlendirme ve kısırlaştırma uygulaması",
                60,
                3500m);

            var dentalService = await EnsureServiceAsync(
                "Diş Temizliği",
                "Tartar temizliği ve ağız-diş sağlığı bakımı",
                45,
                1600m);

            var groomingService = await EnsureServiceAsync(
                "Tıraş ve Bakım",
                "Hijyenik tıraş, tüy bakımı ve tırnak kesimi",
                40,
                950m);

            await context.SaveChangesAsync();

            // İkinci örnek klinik (filtreleme davranışını test etmek için)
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

            var secondClinicService = await context.Services
                .FirstOrDefaultAsync(s => s.Name == "Klinik Danışmanlık" && s.ClinicId == secondClinic.Id);
            if (secondClinicService == null)
            {
                secondClinicService = new Service
                {
                    Name = "Klinik Danışmanlık",
                    Description = "Şube bazlı ön değerlendirme ve danışmanlık hizmeti",
                    DurationMinutes = 25,
                    Price = 500m,
                    ClinicId = secondClinic.Id
                };
                context.Services.Add(secondClinicService);
                await context.SaveChangesAsync();
            }

            // 5. Veteriner Hekimler (Cerrahi, Küçük Hayvan, Dermatoloji)
            async Task<Veterinarian> EnsureVetAsync(string fullName, string specialization, string biography)
            {
                var existing = await context.Veterinarians.FirstOrDefaultAsync(v => v.FullName == fullName);
                if (existing != null)
                {
                    existing.Specialization = specialization;
                    existing.Biography = biography;
                    return existing;
                }

                var created = new Veterinarian
                {
                    FullName = fullName,
                    Specialization = specialization,
                    Biography = biography,
                    IsActive = true,
                    ClinicId = clinic.Id
                };
                context.Veterinarians.Add(created);
                return created;
            }

            var vet1 = await EnsureVetAsync(
                "Uzm. Vet. Hekim Ahmet Kaya",
                "Cerrahi",
                "Cerrahi müdahaleler, kısırlaştırma ve yumuşak doku operasyonları.");

            var vet2 = await EnsureVetAsync(
                "Uzm. Vet. Hekim Zeynep Demir",
                "Küçük Hayvan",
                "Kedi ve köpeklerde muayene, aşı takibi, diş temizliği ve koruyucu hekimlik.");

            var vet3 = await EnsureVetAsync(
                "Uzm. Vet. Hekim Mert Yılmaz",
                "Dermatoloji",
                "Deri ve tüy sağlığı muayeneleri ile tıraş ve bakım uygulamaları.");

            await context.SaveChangesAsync();

            // 6. Hekim - Hizmet eşleşmeleri
            var links = new[]
            {
                new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = checkupService.Id },
                new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = neuteringService.Id },
                new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = checkupService.Id },
                new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = vaccineService.Id },
                new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = dentalService.Id },
                new VeterinarianService { VeterinarianId = vet3.Id, ServiceId = checkupService.Id },
                new VeterinarianService { VeterinarianId = vet3.Id, ServiceId = groomingService.Id }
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

                // 8. Örnek Randevular
                if (!await context.Appointments.AnyAsync())
                {
                    var baseDate = DateTime.Today.AddDays(1);

                    context.Appointments.AddRange(
                        new Appointment
                        {
                            AppointmentDateTime = baseDate.AddHours(10),
                            Status = AppointmentStatus.Confirmed,
                            Notes = "Operasyon öncesi genel değerlendirme",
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
                            Notes = "Koruyucu aşı randevusu",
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