using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinikRHTS.Models
{
    public class Service
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Hizmet adı zorunludur.")]
        [StringLength(100, ErrorMessage = "Hizmet adı en fazla 100 karakter olabilir.")]
        [Display(Name = "Hizmet Adı")]
        public string Name { get; set; } = string.Empty;

        [StringLength(300, ErrorMessage = "Açıklama en fazla 300 karakter olabilir.")]
        [Display(Name = "Açıklama")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Süre bilgisi zorunludur.")]
        [Range(5, 480, ErrorMessage = "Süre 5 ile 480 dakika arasında olmalıdır.")]
        [Display(Name = "Süre (Dakika)")]
        public int DurationMinutes { get; set; } = 30;

        [Required(ErrorMessage = "Ücret bilgisi zorunludur.")]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, 100000, ErrorMessage = "Geçerli bir ücret giriniz.")]
        [Display(Name = "Ücret")]
        public decimal Price { get; set; }

        [Required]
        [Display(Name = "Klinik")]
        public int ClinicId { get; set; }

        public Clinic? Clinic { get; set; }
        public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();
    }
}