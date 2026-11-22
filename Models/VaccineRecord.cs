using System.ComponentModel.DataAnnotations;

namespace VetKlinikRHTS.Models
{
    public class VaccineRecord
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Aşı adı zorunludur.")]
        [StringLength(120, ErrorMessage = "Aşı adı en fazla 120 karakter olabilir.")]
        [Display(Name = "Aşı Adı")]
        public string VaccineName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Uygulama tarihi zorunludur.")]
        [DataType(DataType.Date)]
        [Display(Name = "Uygulama Tarihi")]
        public DateOnly AdministeredDate { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Sonraki Doz Tarihi")]
        public DateOnly? NextDueDate { get; set; }

        [StringLength(50, ErrorMessage = "Parti/Seri no en fazla 50 karakter olabilir.")]
        [Display(Name = "Seri No")]
        public string? BatchNumber { get; set; }

        [StringLength(400, ErrorMessage = "Notlar en fazla 400 karakter olabilir.")]
        [Display(Name = "Notlar")]
        public string? Notes { get; set; }

        [Required]
        [Display(Name = "Hasta")]
        public int PetId { get; set; }

        public Pet? Pet { get; set; }
    }
}