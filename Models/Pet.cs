using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinikRHTS.Models
{
    public class Pet
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Hasta adı zorunludur.")]
        [StringLength(100, ErrorMessage = "Hasta adı en fazla 100 karakter olabilir.")]
        [Display(Name = "Adı")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tür bilgisi zorunludur.")]
        [StringLength(60, ErrorMessage = "Tür bilgisi en fazla 60 karakter olabilir.")]
        [Display(Name = "Tür")]
        public string Species { get; set; } = string.Empty;

        [StringLength(80, ErrorMessage = "Irk bilgisi en fazla 80 karakter olabilir.")]
        [Display(Name = "Irk")]
        public string? Breed { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Doğum Tarihi")]
        public DateOnly? BirthDate { get; set; }

        [Range(0.05, 500.0, ErrorMessage = "Kilo 0.05 ile 500 kg arasında olmalıdır.")]
        [Column(TypeName = "decimal(6,2)")]
        [Display(Name = "Kilo (kg)")]
        public decimal? WeightKg { get; set; }

        [StringLength(300, ErrorMessage = "Fotoğraf yolu en fazla 300 karakter olabilir.")]
        [Display(Name = "Fotoğraf")]
        public string? PhotoPath { get; set; }

        [StringLength(50, ErrorMessage = "Mikroçip numarası en fazla 50 karakter olabilir.")]
        [Display(Name = "Mikroçip No")]
        public string? MicrochipNumber { get; set; }

        [StringLength(500, ErrorMessage = "Notlar en fazla 500 karakter olabilir.")]
        [Display(Name = "Notlar")]
        public string? Notes { get; set; }

        [Required]
        [Display(Name = "Hasta Sahibi")]
        public string OwnerId { get; set; } = string.Empty;

        public ApplicationUser? Owner { get; set; }
    }
}