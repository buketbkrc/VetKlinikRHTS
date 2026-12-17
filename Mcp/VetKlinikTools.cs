using System.ComponentModel;
using System.Security.Claims;
using ModelContextProtocol.Server;
using VetKlinikRHTS.Services;

namespace VetKlinikRHTS.Mcp
{
    [McpServerToolType]
    public class VetKlinikTools
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly AppointmentService _appointmentService;
        private readonly VaccineService _vaccineService;

        public VetKlinikTools(
            IHttpContextAccessor httpContextAccessor,
            AppointmentService appointmentService,
            VaccineService vaccineService)
        {
            _httpContextAccessor = httpContextAccessor;
            _appointmentService = appointmentService;
            _vaccineService = vaccineService;
        }

        [McpServerTool(Name = "uygun_saatler")]
        [Description("Belirli bir hizmet ID ve tarih (yyyy-AA-gg) için boş olan veteriner hekimleri ve saatleri listeler.")]
        public async Task<object> UygunSaatler(
            [Description("Hizmet ID")] int hizmetId,
            [Description("Tarih (yyyy-AA-gg formatında, örn: 2026-12-21)")] string tarih)
        {
            if (!DateOnly.TryParse(tarih, out var date))
                return new { basarili = false, mesaj = "Geçersiz tarih formatı. Örnek: 2026-12-21" };

            var slots = await _appointmentService.GetAvailableSlotsAsync(hizmetId, date);
            if (slots == null)
                return new { basarili = false, mesaj = "Belirtilen hizmet bulunamadı." };

            if (slots.Count == 0)
                return new { basarili = true, uygunSaatler = Array.Empty<object>(), mesaj = "Seçilen tarihte uygun hekim veya boş saat bulunamadı." };

            return new { basarili = true, tarih = date.ToString("yyyy-MM-dd"), uygunSaatler = slots };
        }

        [McpServerTool(Name = "asi_takvimi")]
        [Description("Giriş yapmış kullanıcının evcil hayvanına ait geçmiş ve yaklaşan aşı kayıtlarını döner.")]
        public async Task<object> AsiTakvimi(
            [Description("Evcil hayvanın adı (örn: Pamuk)")] string hayvanAdi)
        {
            var user = _httpContextAccessor.HttpContext?.User;
            var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return new { basarili = false, mesaj = "Yetkilendirme gerekli." };

            bool isStaff = user!.IsInRole("Admin") || user.IsInRole("Veteriner");
            var records = await _vaccineService.GetVaccinesAsync(userId, isStaff, petName: hayvanAdi);
            var renewedIds = VaccineService.GetRenewedRecordIds(records);

            var today = DateOnly.FromDateTime(DateTime.Today);
            var threshold = today.AddDays(30);

            var list = records.Select(v => new
            {
                hayvan = v.Pet?.Name,
                asiAdi = v.VaccineName,
                uygulamaTarihi = v.AdministeredDate.ToString("yyyy-MM-dd"),
                sonrakiDozTarihi = v.NextDueDate?.ToString("yyyy-MM-dd"),
                durum = renewedIds.Contains(v.Id)
                    ? "Güncel"
                    : !v.NextDueDate.HasValue
                        ? "Tarih Yok"
                        : v.NextDueDate.Value < today
                            ? "Gecikmiş"
                            : v.NextDueDate.Value <= threshold
                                ? "Yaklaşıyor"
                                : "Güncel",
                notlar = v.Notes
            }).ToList();

            if (list.Count == 0)
                return new { basarili = true, kayitlar = list, mesaj = "Size ait bu isimde bir evcil hayvanın aşı kaydı bulunamadı." };

            return new { basarili = true, kayitlar = list };
        }

        [McpServerTool(Name = "randevu_olustur")]
        [Description("Beklemede durumunda yeni bir randevu oluşturur; hekim müsait değilse veya çakışma varsa nedenini açıklar.")]
        public async Task<object> RandevuOlustur(
            [Description("Evcil hayvan ID")] int petId,
            [Description("Veteriner hekim ID")] int veterinarianId,
            [Description("Hizmet ID")] int serviceId,
            [Description("Tarih ve saat (yyyy-AA-ggTHH:mm, örn: 2026-12-21T10:00)")] string tarihSaat,
            [Description("Randevu notu (isteğe bağlı)")] string notlar = "")
        {
            var user = _httpContextAccessor.HttpContext?.User;
            var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return new { basarili = false, mesaj = "Yetkilendirme gerekli." };

            if (!DateTime.TryParse(tarihSaat, out var appointmentDateTime))
                return new { basarili = false, mesaj = "Geçersiz tarih/saat formatı. Örnek: 2026-12-21T10:00" };

            var result = await _appointmentService.CreateAppointmentAsync(
                userId,
                user!.IsInRole("Admin"),
                petId,
                veterinarianId,
                serviceId,
                appointmentDateTime,
                notlar);

            if (!result.Success)
                return new { basarili = false, neden = result.ErrorMessage };

            var a = result.Appointment!;
            return new
            {
                basarili = true,
                mesaj = "Randevu Beklemede durumunda oluşturuldu.",
                randevu = new
                {
                    id = a.Id,
                    durum = a.Status.ToString(),
                    tarihSaat = a.AppointmentDateTime.ToString("yyyy-MM-dd HH:mm"),
                    hasta = a.Pet?.Name,
                    hekim = a.Veterinarian?.FullName,
                    hizmet = a.Service?.Name
                }
            };
        }
    }
}