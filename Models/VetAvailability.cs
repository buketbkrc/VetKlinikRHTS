using System.ComponentModel.DataAnnotations;

namespace VetKlinikRHTS.Models
{
    public class VetAvailability
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Gün seçimi zorunludur.")]
        [Display(Name = "Gün")]
        public DayOfWeek DayOfWeek { get; set; }

        [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
        [Display(Name = "Başlangıç Saati")]
        public TimeOnly StartTime { get; set; }

        [Required(ErrorMessage = "Bitiş saati zorunludur.")]
        [Display(Name = "Bitiş Saati")]
        public TimeOnly EndTime { get; set; }

        [Display(Name = "Aktif")]
        public bool IsActive { get; set; } = true;

        [Required]
        [Display(Name = "Veteriner Hekim")]
        public int VeterinarianId { get; set; }

        public Veterinarian? Veterinarian { get; set; }
    }
}