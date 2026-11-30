using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Data
{
    public class VetKlinikDbContext : IdentityDbContext<ApplicationUser>
    {
        public VetKlinikDbContext(DbContextOptions<VetKlinikDbContext> options)
            : base(options)
        {
        }

        public DbSet<Clinic> Clinics { get; set; }
        public DbSet<Service> Services { get; set; }
        public DbSet<Veterinarian> Veterinarians { get; set; }
        public DbSet<VetAvailability> VetAvailabilities { get; set; }
        public DbSet<Pet> Pets { get; set; }
        public DbSet<Appointment> Appointments { get; set; }
        public DbSet<VaccineRecord> VaccineRecords { get; set; }
        public DbSet<VeterinarianService> VeterinarianServices { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Hasta Sahibi (ApplicationUser) -> Evcil Hayvanlar (Pet)
            builder.Entity<Pet>()
                .HasOne(p => p.Owner)
                .WithMany()
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            // Evcil Hayvan (Pet) -> Aşı Kayıtları (VaccineRecord)
            builder.Entity<VaccineRecord>()
                .HasOne(v => v.Pet)
                .WithMany()
                .HasForeignKey(v => v.PetId)
                .OnDelete(DeleteBehavior.Cascade);

            // Evcil Hayvan (Pet) -> Randevular (Appointment)
            builder.Entity<Appointment>()
                .HasOne(a => a.Pet)
                .WithMany()
                .HasForeignKey(a => a.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            // Veteriner (Veterinarian) -> Randevular (Appointment)
            builder.Entity<Appointment>()
                .HasOne(a => a.Veterinarian)
                .WithMany()
                .HasForeignKey(a => a.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);

            // Hizmet (Service) -> Randevular (Appointment)
            builder.Entity<Appointment>()
                .HasOne(a => a.Service)
                .WithMany()
                .HasForeignKey(a => a.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);
            // Klinik (Clinic) -> Hizmetler (Service)
            builder.Entity<Service>()
                .HasOne(s => s.Clinic)
                .WithMany()
                .HasForeignKey(s => s.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            // Klinik (Clinic) -> Veteriner Hekimler (Veterinarian)
            builder.Entity<Veterinarian>()
                .HasOne(v => v.Clinic)
                .WithMany()
                .HasForeignKey(v => v.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            // Veteriner Hekim (Veterinarian) -> Kullanıcı Hesabı (ApplicationUser - opsiyonel)
            builder.Entity<Veterinarian>()
                .HasOne(v => v.User)
                .WithMany()
                .HasForeignKey(v => v.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            // Veteriner Hekim (Veterinarian) -> Çalışma Saatleri (VetAvailability)
            builder.Entity<VetAvailability>()
                .HasOne(va => va.Veterinarian)
                .WithMany()
                .HasForeignKey(va => va.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            // Veteriner Hekim (Veterinarian) <-> Hizmet (Service) çoka-çok ara tablo
            builder.Entity<VeterinarianService>()
                .HasKey(vs => new { vs.VeterinarianId, vs.ServiceId });

            builder.Entity<VeterinarianService>()
                .HasOne(vs => vs.Veterinarian)
                .WithMany(v => v.VeterinarianServices)
                .HasForeignKey(vs => vs.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<VeterinarianService>()
                .HasOne(vs => vs.Service)
                .WithMany(s => s.VeterinarianServices)
                .HasForeignKey(vs => vs.ServiceId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}