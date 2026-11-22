using System.ComponentModel.DataAnnotations;

namespace VetKlinikRHTS.Models
{
    public class Clinic
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Klinik adı zorunludur.")]
        [StringLength(150, ErrorMessage = "Klinik adı en fazla 150 karakter olabilir.")]
        [Display(Name = "Klinik Adı")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Adres alanı zorunludur.")]
        [StringLength(300, ErrorMessage = "Adres en fazla 300 karakter olabilir.")]
        [Display(Name = "Adres")]
        public string Address { get; set; } = string.Empty;

        [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
        [StringLength(25)]
        [Display(Name = "Telefon")]
        public string? PhoneNumber { get; set; }

        [StringLength(150)]
        [Display(Name = "Çalışma Saatleri")]
        public string? WorkingHours { get; set; }
    }
}