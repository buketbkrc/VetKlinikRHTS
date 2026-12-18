using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinikRHTS.Models
{
    public class ClinicsIndexViewModel
    {
        public List<Clinic> Clinics { get; set; } = new();
        public List<Service> Services { get; set; } = new();
        public int? SelectedClinicId { get; set; }
        public string SearchTerm { get; set; } = string.Empty;
    }

    public class ClinicFormViewModel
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
        [StringLength(25, ErrorMessage = "Telefon numarası en fazla 25 karakter olabilir.")]
        [Display(Name = "Telefon")]
        public string? PhoneNumber { get; set; }

        [StringLength(150, ErrorMessage = "Çalışma saatleri en fazla 150 karakter olabilir.")]
        [Display(Name = "Çalışma Saatleri")]
        public string? WorkingHours { get; set; }
    }

    public class ServiceFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
        [Display(Name = "Klinik")]
        public int? ClinicId { get; set; }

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
        public int? DurationMinutes { get; set; } = 30;

        [Required(ErrorMessage = "Ücret bilgisi zorunludur.")]
        [Range(0, 100000, ErrorMessage = "Geçerli bir ücret giriniz.")]
        [Display(Name = "Ücret")]
        public decimal? Price { get; set; }

        public IEnumerable<SelectListItem> ClinicList { get; set; } = Enumerable.Empty<SelectListItem>();
    }
}