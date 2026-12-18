# VetKlinikRHTS — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci Numarası:** `B241200373`
- **Adı Soyadı:** `Buket Bakırcı`
- **Ders Grubu:** `A`
- **GitHub Bağlantısı:** `https://github.com/buketbkrc/VetKlinikRHTS`

---

## 1. Proje Hakkında

**VetKlinikRHTS**, ASP.NET Core MVC (.NET 10) kullanılarak geliştirilmiş bir **Veteriner Kliniği Randevu ve Hasta Takip Sistemi**dir. Uygulama; veteriner kliniklerinin sunduğu hizmetleri, veteriner hekimlerin uzmanlık alanlarını ve çalışma saatlerini, hayvan sahiplerinin evcil hayvan profillerini, aşı takvimini ve çakışma kontrollü randevu süreçlerini tek bir çatı altında yönetir.

Proje kapsamında ayrıca veri alışverişi için **REST API** uçları ve yapay zekâ istemcilerinin (MCP Inspector, Claude Desktop, VS Code vb.) doğrudan kullanabileceği yetkilendirme korumalı bir **MCP (Model Context Protocol)** sunucusu yer almaktadır.

### Kullanılan Teknolojiler
- **Backend & Web Framework:** ASP.NET Core MVC (.NET 10 LTS), C#
- **Veritabanı & ORM:** Microsoft SQL Server (`Server=.` / LocalDB / SQLEXPRESS), Entity Framework Core (Code First, Migrations), LINQ
- **Kimlik Doğrulama & Yetkilendirme:** ASP.NET Core Identity (Rol bazlı yetkilendirme; MVC ve `/api/*` uçları için Cookie Auth, `/mcp` ucu için Cookie & Basic Auth desteği)
- **Yapay Zekâ Entegrasyonu:** `ModelContextProtocol.AspNetCore` (Streamable HTTP MCP Sunucusu)
- **Frontend & Yerelleştirme:** Razor Views, Bootstrap 5, Bootstrap Icons, HTML5, CSS3, JavaScript, jQuery Validation, `tr-TR` kültür/ondalık doğrulama desteği

### Temel Modüller ve CRUD Yapısı
- **Klinikler ve Hizmetler (`ClinicsController`):** Klinik ekleme, düzenleme, silme ve kliniklere bağlı hizmetlerin (süre, ücret, açıklama) yönetimi.
- **Veteriner Hekimler (`VeterinariansController`):** Hekim profilleri, verebildikleri hizmet eşleştirmeleri (`VeterinarianServices`) ve haftalık çalışma/müsaitlik saatleri (`VetAvailabilities`).
- **Evcil Hayvanlar (`PetsController`):** Hayvan sahiplerine ait evcil hayvan kayıtları (tür, ırk, doğum tarihi, kilo, mikroçip, notlar).
- **Randevular (`AppointmentsController`):** Hizmet süresini ve hekim müsaitliğini dikkate alan çakışma kontrollü randevu oluşturma, onay/red/iptal ve muayene notu girişi.
- **Aşı Takibi (`VaccinationsController`):** Evcil hayvanlara uygulanan aşıların ve sonraki doz tarihlerinin kaydı; *Gecikmiş*, *Yaklaşıyor* ve *Güncel* durum takibi.
- **Raporlama (`ReportsController`):** Tarih aralığı ve duruma göre LINQ `GroupBy` ile veritabanı tarafında hesaplanan klinik/hizmet gelir ve randevu raporları ile CSV dışa aktarma.

### Rol Bazlı Yetkilendirme ve Güvenlik
- **Admin:** Klinik, hizmet, veteriner hekim, hekim müsaitlik saatleri, tüm randevular, aşı kayıtları ve gelir/performans raporlarını yönetir.
- **Veteriner:** Kendisine ait randevuları görüntüler, onaylar veya reddeder; muayeneyi tamamlayarak muayene notu ve aşı kaydı oluşturur.
- **Üye (Hayvan Sahibi):** Kayıt/giriş sayfası üzerinden üye olur; yalnızca kendi evcil hayvanlarını ekler/düzenler, uygun hekim ve saat aralığına randevu oluşturur ve kendi hayvanlarının aşı geçmişini takip eder. Tüm veri erişimlerinde sahiplik (IDOR) kontrolü uygulanır.

---

## 2. Veritabanı Modeli (ER Diyagramı)

Veritabanı **Entity Framework Core Code First** yaklaşımı ile oluşturulmuştur. Temel tablolar ve ilişkiler:

- **Clinics (`1`) → (`N`) Services:** Klinik ve sunduğu hizmetler (süre, ücret).
- **Clinics (`1`) → (`N`) Veterinarians:** Klinikte görev yapan veteriner hekimler.
- **AspNetUsers (`0..1`) → (`0..1`) Veterinarians:** Veteriner kullanıcı hesaplarının hekim profilleriyle opsiyonel bağlantısı (`UserId`, silmede `SetNull`).
- **Veterinarians (`M`) ↔ (`N`) Services (`VeterinarianServices`):** Hekimlerin verebildiği hizmetler.
- **Veterinarians (`1`) → (`N`) VetAvailabilities:** Hekimlerin haftalık gün/saat müsaitlik aralıkları.
- **AspNetUsers (`1`) → (`N`) Pets:** Hayvan sahipleri ve evcil hayvanları (`OwnerId`).
- **Pets (`1`) → (`N`) VaccineRecords:** Evcil hayvanların geçmiş ve planlanan sonraki doz aşı kayıtları.
- **Pets / Veterinarians / Services → Appointments:** Süre bazlı çakışma kontrolü ve muayene notu (`ExaminationNote`) içeren randevu kayıtları.

![Veritabanı ER Diyagramı](docs/er-diyagrami.png)

---

## 3. Uygulama Ekran Görüntüleri

### Ana Sayfa ve Modüller
![Ana Sayfa](docs/anasayfa.png)

### Klinikler ve Hizmetler
![Klinikler ve Hizmetler](docs/hizmetler.png)

### Veteriner Hekimler ve Müsaitlik Saatleri
![Veteriner Hekimler](docs/veterinerler.png)

### Evcil Hayvan Kayıtları
![Evcil Hayvanlar](docs/evcil-hayvanlar.png)

### Randevu Oluşturma ve Hekim Yoğunluğu
![Randevu Oluşturma](docs/randevu-al.png)

### Randevu Yönetimi ve Muayene Notu
![Randevularım](docs/randevular.png)

### Aşı Takibi (Gecikmiş / Yaklaşan / Güncel Durumları)
![Aşı Takibi](docs/asi-takibi.png)

### Raporlama ve CSV Dışa Aktarma
![Raporlar](docs/raporlar.png)

---

## 4. REST API Kullanımı

Tüm REST API uçları entity yerine DTO döndürür, LINQ ile veritabanı filtrelemesi yapar ve uygun HTTP durum kodlarını (`200`, `201`, `400`, `401`, `403`, `404`, `409`) kullanır. Yetkisiz API isteklerinde login sayfasına yönlendirme yerine `401 Unauthorized` döner.

| Metot | Uç Nokta (Endpoint) | Açıklama | Yetki |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/clinics` | Tüm klinikleri listeler | Giriş yapmış kullanıcı |
| `GET` | `/api/clinics/{id}` | ID'ye göre klinik bilgisini döner | Giriş yapmış kullanıcı |
| `GET` | `/api/clinics/{id}/services` | Kliniğe ait hizmetleri listeler | Giriş yapmış kullanıcı |
| `GET` | `/api/veterinarians?clinicId=&specialization=` | Klinik ve uzmanlık alanına göre aktif hekimleri listeler | Giriş yapmış kullanıcı |
| `GET` | `/api/veterinarians/{id}` | Hekim detayını ve aktif randevu sayısını döner | Giriş yapmış kullanıcı |
| `GET` | `/api/appointments?status=` | Rolüne göre kullanıcının randevularını listeler | Giriş yapmış kullanıcı |
| `GET` | `/api/appointments/{id}` | Sahiplik/hekim kontrolü yaparak randevu detayını döner | Giriş yapmış kullanıcı |
| `GET` | `/api/appointments/available-slots?serviceId=&date=` | Belirli tarih ve hizmet için uygun hekim ve boş saatleri hesaplar | Giriş yapmış kullanıcı |
| `POST` | `/api/appointments` | Çakışma ve müsaitlik kontrolü yaparak yeni randevu oluşturur (`201 Created`) | `Üye`, `Admin` |
| `PATCH` | `/api/appointments/{id}/status` | Randevu durumunu günceller ve tamamlanan randevulara muayene notu ekler | `Admin`, `Veteriner` |
| `GET` | `/api/vaccinations?petId=&filter=` | Hayvana ve duruma (`overdue`, `upcoming`, `due`) göre aşı kayıtlarını filtreler | Giriş yapmış kullanıcı |
| `GET` | `/api/vaccinations/{id}` | Sahiplik/yetki kontrolü ile tekil aşı kaydını döner | Giriş yapmış kullanıcı |
| `POST` | `/api/vaccinations` | Yeni aşı kaydı oluşturur (`201 Created`) | `Admin`, `Veteriner` |

### Örnek REST API İsteği ve Cevabı

**İstek (`GET /api/veterinarians?clinicId=1&specialization=Cerrahi`):**
```http
GET /api/veterinarians?clinicId=1&specialization=Cerrahi HTTP/1.1
Host: localhost:7079
Cookie: .AspNetCore.Identity.Application=<oturum_cerezi>
```

**Cevap (`200 OK`):**
```json
[
  {
    "id": 1,
    "fullName": "Uzm. Vet. Hekim Ahmet Kaya",
    "specialization": "Cerrahi",
    "biography": "Cerrahi müdahaleler, kısırlaştırma ve yumuşak doku operasyonları.",
    "clinicId": 1,
    "clinicName": "VetRHTS Merkez Kliniği",
    "activeAppointmentCount": 2
  }
]
```

**İstek (`GET /api/appointments/available-slots?serviceId=1&date=2026-12-23`):**
```http
GET /api/appointments/available-slots?serviceId=1&date=2026-12-23 HTTP/1.1
Host: localhost:7079
Cookie: .AspNetCore.Identity.Application=<oturum_cerezi>
```

**Cevap (`200 OK`):**
```json
[
  {
    "veterinarianId": 1,
    "veterinarianName": "Uzm. Vet. Hekim Ahmet Kaya",
    "specialization": "Cerrahi",
    "availableTimes": [
      "09:00",
      "09:30",
      "10:00",
      "10:30",
      "11:00",
      "11:30",
      "12:00",
      "12:30",
      "13:00",
      "13:30",
      "14:00",
      "14:30",
      "15:00",
      "15:30",
      "16:00",
      "16:30"
    ]
  }
]
```

---

## 5. Yapay Zekâ Entegrasyonu — MCP (Model Context Protocol)

Uygulama, `ModelContextProtocol.AspNetCore` paketi ile `/mcp` adresinden **Streamable HTTP** taşımasını kullanan bir MCP sunucusu sunar. Tüm MCP araçları doğrudan MVC ve REST API ile aynı servis katmanını (`AppointmentService`, `VaccineService`) kullanır ve yetkilendirme (`Cookie` veya `Basic Auth`) ile korunur.

### Sunulan MCP Araçları
1. **`uygun_saatler(hizmetId, tarih)`** — Seçilen hizmet ve `yyyy-AA-gg` tarihine göre uygun hekimleri ve boş saat dilimlerini döner.
2. **`asi_takvimi(hayvanAdi)`** — Giriş yapmış kullanıcının (veya personelin) evcil hayvanına ait geçmiş, güncel, yaklaşan ve gecikmiş aşı kayıtlarını döner.
3. **`randevu_olustur(petId, veterinarianId, serviceId, tarihSaat, notlar)`** — Hekim çalışma saatleri ve mevcut randevularla çakışma kontrolünü yaparak `Pending` (`Beklemede`) durumunda yeni randevu oluşturur; uygunsuzluk varsa nedenini açıklar.

### MCP İstemcisi (MCP Inspector) Çağrı Ekran Görüntüleri

**Araç Listesi ve Çağrı Arayüzü (`randevu_olustur`):**
![MCP Inspector Araçları](docs/mcp.png)

**`uygun_saatler` Araç Çıktısı:**
![MCP uygun_saatler Sonucu](docs/mcp.uygun-saatler.png)

**`asi_takvimi` Araç Çıktısı:**
![MCP asi_takvimi Sonucu](docs/mcp.asi.png)

**`randevu_olustur` Araç Çıktısı:**
![MCP randevu_olustur Sonucu](docs/mcp.randevu.png)

---

## 6. Kurulum ve Çalıştırma

1. Depoyu klonlayın:
   ```bash
   git clone https://github.com/buketbkrc/VetKlinikRHTS.git
   cd VetKlinikRHTS
   ```
2. `appsettings.json` içindeki `DefaultConnection` bağlantı dizesini kendi yerel SQL Server örneğinize göre kontrol edin (varsayılan olarak `Trusted_Connection=True` kullanır, parola veya gizli anahtar içermez).
3. Veritabanı migration'larını uygulayın:
   ```bash
   dotnet ef database update
   ```
   *(Visual Studio Package Manager Console üzerinden `Update-Database` komutu da kullanılabilir.)*
4. Uygulamayı çalıştırın:
   ```bash
   dotnet run
   ```
5. Uygulama ilk açılışta `SeedData` aracılığıyla örnek klinik, hizmet, veteriner hekim, müsaitlik, evcil hayvan, aşı/randevu kayıtları ve kullanıcı rollerini otomatik olarak oluşturur.
