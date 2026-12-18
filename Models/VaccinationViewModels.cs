using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinikRHTS.Models
{
    public class VaccinationIndexViewModel
    {
        public List<VaccineRecord> Records { get; set; } = new();
        public IEnumerable<SelectListItem> Pets { get; set; } = Enumerable.Empty<SelectListItem>();
        public int? SelectedPetId { get; set; }
        public string Filter { get; set; } = string.Empty;
        public bool IsStaff { get; set; }
        public bool IsMember { get; set; }
        public DateOnly Today { get; set; }
        public DateOnly Threshold { get; set; }
        public HashSet<int> RenewedIds { get; set; } = new();
        public Dictionary<int, List<Appointment>> ActiveAppointmentsByPet { get; set; } = new();
    }

    public class VaccinationDetailsViewModel
    {
        public VaccineRecord Record { get; set; } = null!;
        public bool IsStaff { get; set; }
        public DateOnly Today { get; set; }
        public DateOnly Threshold { get; set; }
    }

    public class VaccineFormViewModel : IValidatableObject
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Hasta seçimi zorunludur.")]
        [Display(Name = "Hasta")]
        public int? PetId { get; set; }

        [Required(ErrorMessage = "Aşı adı zorunludur.")]
        [StringLength(120, ErrorMessage = "Aşı adı en fazla 120 karakter olabilir.")]
        [Display(Name = "Aşı Adı")]
        public string VaccineName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Uygulama tarihi zorunludur.")]
        [DataType(DataType.Date)]
        [Display(Name = "Uygulama Tarihi")]
        public DateOnly? AdministeredDate { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Sonraki Doz Tarihi")]
        public DateOnly? NextDueDate { get; set; }

        [StringLength(50, ErrorMessage = "Parti/Seri no en fazla 50 karakter olabilir.")]
        [Display(Name = "Seri No")]
        public string? BatchNumber { get; set; }

        [StringLength(400, ErrorMessage = "Notlar en fazla 400 karakter olabilir.")]
        [Display(Name = "Notlar")]
        public string? Notes { get; set; }

        public IEnumerable<SelectListItem> Pets { get; set; } = Enumerable.Empty<SelectListItem>();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (AdministeredDate.HasValue && NextDueDate.HasValue && NextDueDate.Value < AdministeredDate.Value)
            {
                yield return new ValidationResult(
                    "Sonraki doz tarihi uygulama tarihinden önce olamaz.",
                    [nameof(NextDueDate)]);
            }
        }
    }
}