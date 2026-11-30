using System.ComponentModel.DataAnnotations;

namespace VetKlinikRHTS.Models
{
    public class VeterinarianService
    {
        [Display(Name = "Veteriner Hekim")]
        public int VeterinarianId { get; set; }

        public Veterinarian? Veterinarian { get; set; }

        [Display(Name = "Hizmet")]
        public int ServiceId { get; set; }

        public Service? Service { get; set; }
    }
}