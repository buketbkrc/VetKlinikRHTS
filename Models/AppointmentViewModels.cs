using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinikRHTS.Models
{
    public class AppointmentsIndexViewModel
    {
        public List<Appointment> Appointments { get; set; } = new();
        public AppointmentStatus? StatusFilter { get; set; }
    }

    public class AppointmentCreateViewModel
    {
        [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")]
        [Display(Name = "Randevu Tarihi ve Saati")]
        public DateTime? AppointmentDateTime { get; set; }

        [Required(ErrorMessage = "Hasta seçimi zorunludur.")]
        [Display(Name = "Hasta")]
        public int? PetId { get; set; }

        [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
        [Display(Name = "Veteriner Hekim")]
        public int? VeterinarianId { get; set; }

        [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
        [Display(Name = "Hizmet")]
        public int? ServiceId { get; set; }

        [StringLength(500, ErrorMessage = "Notlar en fazla 500 karakter olabilir.")]
        [Display(Name = "Notlar")]
        public string? Notes { get; set; }

        public IEnumerable<SelectListItem> Pets { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> Veterinarians { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> Services { get; set; } = Enumerable.Empty<SelectListItem>();
        public List<DueVaccineOptionItem> DueVaccines { get; set; } = new();
        public List<VetWorkloadItem> VetWorkloads { get; set; } = new();
    }

    public class DueVaccineOptionItem
    {
        public int PetId { get; set; }
        public string VaccineName { get; set; } = string.Empty;
        public string NextDueDateText { get; set; } = string.Empty;
        public bool IsOverdue { get; set; }
        public bool HasAppointment { get; set; }
    }

    public class VetWorkloadItem
    {
        public int VeterinarianId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? Specialization { get; set; }
        public int AppointmentCount { get; set; }
    }
}