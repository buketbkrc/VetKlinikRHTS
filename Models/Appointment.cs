using System.ComponentModel.DataAnnotations;

namespace VetKlinikRHTS.Models
{
    public enum AppointmentStatus
    {
        [Display(Name = "Beklemede")]
        Pending = 0,

        [Display(Name = "Onaylandı")]
        Confirmed = 1,

        [Display(Name = "Tamamlandı")]
        Completed = 2,

        [Display(Name = "İptal Edildi")]
        Cancelled = 3
    }

    public class Appointment
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")]
        [Display(Name = "Randevu Tarihi ve Saati")]
        public DateTime AppointmentDateTime { get; set; }

        [Required]
        [Display(Name = "Durum")]
        public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

        [StringLength(500, ErrorMessage = "Notlar en fazla 500 karakter olabilir.")]
        [Display(Name = "Notlar")]
        public string? Notes { get; set; }

        [StringLength(1000, ErrorMessage = "Muayene notu en fazla 1000 karakter olabilir.")]
        [Display(Name = "Muayene Notu")]
        public string? ExaminationNote { get; set; }

        [Required(ErrorMessage = "Hasta seçimi zorunludur.")]
        [Display(Name = "Hasta")]
        public int PetId { get; set; }

        public Pet? Pet { get; set; }

        [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
        [Display(Name = "Veteriner Hekim")]
        public int VeterinarianId { get; set; }

        public Veterinarian? Veterinarian { get; set; }

        [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
        [Display(Name = "Hizmet")]
        public int ServiceId { get; set; }

        public Service? Service { get; set; }
    }
}