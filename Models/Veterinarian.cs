using System.ComponentModel.DataAnnotations;

namespace VetKlinikRHTS.Models
{
    public class Veterinarian
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Hekim adı soyadı zorunludur.")]
        [StringLength(120, ErrorMessage = "Ad soyad en fazla 120 karakter olabilir.")]
        [Display(Name = "Veteriner Hekim")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Uzmanlık alanı zorunludur.")]
        [StringLength(120, ErrorMessage = "Uzmanlık alanı en fazla 120 karakter olabilir.")]
        [Display(Name = "Uzmanlık Alanı")]
        public string Specialization { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "Biyografi en fazla 500 karakter olabilir.")]
        [Display(Name = "Hakkında")]
        public string? Biography { get; set; }

        [Display(Name = "Aktif")]
        public bool IsActive { get; set; } = true;

        [Required]
        [Display(Name = "Klinik")]
        public int ClinicId { get; set; }

        public Clinic? Clinic { get; set; }

        [Display(Name = "Kullanıcı Hesabı")]
        public string? UserId { get; set; }

        public ApplicationUser? User { get; set; }
        public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();
    }
}