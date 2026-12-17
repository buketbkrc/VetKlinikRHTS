using Microsoft.EntityFrameworkCore;
using VetKlinikRHTS.Data;
using VetKlinikRHTS.Models;

namespace VetKlinikRHTS.Services
{
    public record AppointmentActionResult(
        bool Success,
        int StatusCode,
        string? ErrorField,
        string? ErrorMessage,
        Appointment? Appointment = null);

    public record AvailableVetSlotsDto(
        int VeterinarianId,
        string VeterinarianName,
        string Specialization,
        List<string> AvailableTimes);

    public class AppointmentService
    {
        private readonly VetKlinikDbContext _context;

        public AppointmentService(VetKlinikDbContext context)
        {
            _context = context;
        }

        public async Task<List<AvailableVetSlotsDto>?> GetAvailableSlotsAsync(int serviceId, DateOnly date)
        {
            var service = await _context.Services
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == serviceId);

            if (service == null)
                return null;

            int duration = service.DurationMinutes > 0 ? service.DurationMinutes : 30;
            var dayOfWeek = date.DayOfWeek;
            var dayBase = date.ToDateTime(TimeOnly.MinValue);
            var nextDay = dayBase.AddDays(1);

            var vets = await _context.Veterinarians
                .AsNoTracking()
                .Where(v => v.IsActive
                         && v.ClinicId == service.ClinicId
                         && v.VeterinarianServices.Any(vs => vs.ServiceId == serviceId))
                .OrderBy(v => v.FullName)
                .ToListAsync();

            if (vets.Count == 0)
                return new List<AvailableVetSlotsDto>();

            var vetIds = vets.Select(v => v.Id).ToList();

            var availabilities = await _context.VetAvailabilities
                .AsNoTracking()
                .Where(a => vetIds.Contains(a.VeterinarianId) && a.IsActive && a.DayOfWeek == dayOfWeek)
                .OrderBy(a => a.StartTime)
                .ToListAsync();

            var existingAppointments = await _context.Appointments
                .AsNoTracking()
                .Include(a => a.Service)
                .Where(a => vetIds.Contains(a.VeterinarianId)
                         && a.Status != AppointmentStatus.Cancelled
                         && a.AppointmentDateTime >= dayBase.AddDays(-1)
                         && a.AppointmentDateTime < nextDay)
                .ToListAsync();

            var result = new List<AvailableVetSlotsDto>();

            foreach (var vet in vets)
            {
                var vetSlots = availabilities.Where(a => a.VeterinarianId == vet.Id).ToList();
                if (vetSlots.Count == 0)
                    continue;

                var busyRanges = existingAppointments
                    .Where(a => a.VeterinarianId == vet.Id)
                    .Select(a =>
                    {
                        var d = a.Service?.DurationMinutes > 0 ? a.Service.DurationMinutes : 30;
                        return (Start: a.AppointmentDateTime, End: a.AppointmentDateTime.AddMinutes(d));
                    })
                    .ToList();

                var times = new List<string>();
                foreach (var avail in vetSlots)
                {
                    var availStart = dayBase.Add(avail.StartTime.ToTimeSpan());
                    var availEnd = dayBase.Add(avail.EndTime.ToTimeSpan());

                    for (var slotStart = availStart; slotStart.AddMinutes(duration) <= availEnd; slotStart = slotStart.AddMinutes(30))
                    {
                        if (slotStart <= DateTime.Now)
                            continue;

                        var slotEnd = slotStart.AddMinutes(duration);
                        bool hasConflict = busyRanges.Any(b => slotStart < b.End && slotEnd > b.Start);
                        if (!hasConflict)
                        {
                            var hhmm = slotStart.ToString("HH:mm");
                            if (!times.Contains(hhmm))
                                times.Add(hhmm);
                        }
                    }
                }

                if (times.Count > 0)
                {
                    result.Add(new AvailableVetSlotsDto(vet.Id, vet.FullName, vet.Specialization, times));
                }
            }

            return result;
        }

        public async Task<AppointmentActionResult> CreateAppointmentAsync(
            string userId,
            bool isAdmin,
            int petId,
            int veterinarianId,
            int serviceId,
            DateTime appointmentDateTime,
            string? notes)
        {
            var pet = await _context.Pets
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == petId);

            if (pet == null || (!isAdmin && pet.OwnerId != userId))
                return new(false, 400, nameof(Appointment.PetId), "Geçerli bir evcil hayvan seçiniz.");

            if (appointmentDateTime <= DateTime.Now)
                return new(false, 400, nameof(Appointment.AppointmentDateTime), "Randevu tarihi ve saati ileri bir zaman olmalıdır.");

            var service = await _context.Services
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == serviceId);

            if (service == null)
                return new(false, 400, nameof(Appointment.ServiceId), "Geçerli bir hizmet seçiniz.");

            var vet = await _context.Veterinarians
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == veterinarianId && v.IsActive);

            if (vet == null)
                return new(false, 400, nameof(Appointment.VeterinarianId), "Geçerli ve aktif bir veteriner hekim seçiniz.");

            if (service.ClinicId != vet.ClinicId)
                return new(false, 400, nameof(Appointment.VeterinarianId), "Seçilen veteriner hekim bu hizmeti sunan klinikte görev yapmıyor.");

            // 1. Hekim bu hizmeti verebiliyor mu?
            bool canProvideService = await _context.VeterinarianServices
                .AsNoTracking()
                .AnyAsync(vs => vs.VeterinarianId == vet.Id && vs.ServiceId == service.Id);

            if (!canProvideService)
                return new(false, 400, nameof(Appointment.VeterinarianId), "Seçilen veteriner hekim bu hizmeti vermemektedir.");

            // 2. Hekimin seçilen gün ve saatte müsaitliği var mı? (hizmet süresi dahil)
            var start = appointmentDateTime;
            var duration = service.DurationMinutes > 0 ? service.DurationMinutes : 30;
            var end = start.AddMinutes(duration);

            var startTime = TimeOnly.FromDateTime(start);
            var endTime = TimeOnly.FromDateTime(end);

            bool isWithinAvailability = end.Date == start.Date && await _context.VetAvailabilities
                .AsNoTracking()
                .AnyAsync(a =>
                    a.VeterinarianId == vet.Id &&
                    a.IsActive &&
                    a.DayOfWeek == start.DayOfWeek &&
                    a.StartTime <= startTime &&
                    a.EndTime >= endTime);

            if (!isWithinAvailability)
                return new(false, 400, nameof(Appointment.AppointmentDateTime), "Seçilen gün veya saat aralığı veteriner hekimin çalışma saatleri dışındadır.");

            // 3. Aynı gün içinde başka bir randevuyla çakışma var mı?
            var dayStart = start.Date.AddDays(-1);
            var dayEnd = end.Date.AddDays(1);

            var candidates = await _context.Appointments
                .AsNoTracking()
                .Include(a => a.Service)
                .Where(a => a.VeterinarianId == vet.Id
                         && a.Status != AppointmentStatus.Cancelled
                         && a.AppointmentDateTime >= dayStart
                         && a.AppointmentDateTime < dayEnd)
                .ToListAsync();

            bool hasConflict = candidates.Any(a =>
            {
                var existingStart = a.AppointmentDateTime;
                var existingDuration = a.Service?.DurationMinutes > 0 ? a.Service.DurationMinutes : 30;
                var existingEnd = existingStart.AddMinutes(existingDuration);
                return start < existingEnd && end > existingStart;
            });

            if (hasConflict)
                return new(false, 409, nameof(Appointment.AppointmentDateTime), "Seçilen saat aralığında veteriner hekimin başka bir randevusu bulunuyor.");

            var appointment = new Appointment
            {
                PetId = petId,
                VeterinarianId = veterinarianId,
                ServiceId = serviceId,
                AppointmentDateTime = appointmentDateTime,
                Status = AppointmentStatus.Pending,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
            };

            _context.Appointments.Add(appointment);
            await _context.SaveChangesAsync();

            appointment.Pet = pet;
            appointment.Veterinarian = vet;
            appointment.Service = service;

            return new(true, 201, null, null, appointment);
        }

        public async Task<AppointmentActionResult> UpdateStatusAsync(
            int appointmentId,
            AppointmentStatus newStatus,
            string? userId,
            bool isAdmin,
            string? examinationNote = null)
        {
            var appointment = await _context.Appointments
                .Include(a => a.Service)
                .FirstOrDefaultAsync(a => a.Id == appointmentId);
            if (appointment == null)
                return new(false, 404, null, "Randevu bulunamadı.");

            if (!isAdmin)
            {
                var vetId = await _context.Veterinarians
                    .AsNoTracking()
                    .Where(v => v.UserId == userId)
                    .Select(v => (int?)v.Id)
                    .FirstOrDefaultAsync();

                if (!vetId.HasValue || appointment.VeterinarianId != vetId.Value)
                    return new(false, 403, null, "Yalnızca kendi randevularınızın durumunu güncelleyebilirsiniz.");
            }

            bool isValidTransition = (appointment.Status, newStatus) switch
            {
                (AppointmentStatus.Pending, AppointmentStatus.Confirmed) => true,
                (AppointmentStatus.Pending, AppointmentStatus.Cancelled) => true,
                (AppointmentStatus.Confirmed, AppointmentStatus.Completed) => true,
                (AppointmentStatus.Confirmed, AppointmentStatus.Cancelled) => true,
                _ => false
            };

            if (!isValidTransition)
                return new(false, 400, null, "Bu randevu için seçilen durum geçişi geçerli değil.");

            if (newStatus == AppointmentStatus.Confirmed && appointment.AppointmentDateTime <= DateTime.Now)
                return new(false, 400, null, "Tarihi geçmiş bir randevu onaylanamaz; yalnızca iptal edilebilir.");

            if (newStatus == AppointmentStatus.Completed)
            {
                if (!string.IsNullOrWhiteSpace(examinationNote))
                {
                    appointment.ExaminationNote = examinationNote.Trim();
                }

                if (appointment.Service != null &&
                    appointment.Service.Name.Contains("Aşı", StringComparison.OrdinalIgnoreCase))
                {
                    var administeredDate = DateOnly.FromDateTime(appointment.AppointmentDateTime);
                    var vaccineName = !string.IsNullOrWhiteSpace(appointment.Notes) && appointment.Notes.Trim().Length <= 120
                        ? appointment.Notes.Trim()
                        : appointment.Service.Name;

                    bool alreadyExists = await _context.VaccineRecords.AnyAsync(v =>
                        v.PetId == appointment.PetId &&
                        v.AdministeredDate == administeredDate &&
                        v.VaccineName == vaccineName);

                    if (!alreadyExists)
                    {
                        _context.VaccineRecords.Add(new VaccineRecord
                        {
                            PetId = appointment.PetId,
                            VaccineName = vaccineName,
                            AdministeredDate = administeredDate,
                            NextDueDate = administeredDate.AddYears(1),
                            Notes = appointment.ExaminationNote is { Length: > 400 }
                                ? appointment.ExaminationNote[..400]
                                : appointment.ExaminationNote
                        });
                    }
                }
            }

            appointment.Status = newStatus;
            await _context.SaveChangesAsync();

            return new(true, 200, null, null, appointment);
        }
    }
}