# Atölye — Online Kuaför Randevu ve Hizmet Rezervasyon Uygulaması

Kırklareli Üniversitesi · Mühendislik Fakültesi · Yazılım Mühendisliği Bölümü

Ders: Web Programlama · Final projesi

Müşteriler birden çok hizmet seçip o hizmetlerin tamamını verebilen çalışandan uygun saate randevu alır. Çalışanlar yalnızca kendi takvimini görür ve başlamış randevularını tamamlar. Yönetici hizmetleri, çalışan yetkinliklerini, çalışma saatlerini ve kapalı saatleri yönetir. Tüm kalıcı kayıtlar aynı ilişkisel veritabanında tutulur.

**Kurulum:** yalnızca .NET 9 SDK gerekir, SQLite kendiliğinden gelir. Projeyi bir yapay zekâ aracına verdiyseniz [3. bölümdeki](#3-çalıştırma-adımları) adımları izlemesini söyleyin.

| Ana sayfa | Hizmetler |
|---|---|
| ![Ana sayfa: başlık ve salon fotoğrafı; altında hizmet, çalışan ve gün seçimi ile bugün kimde hangi saatin boş olduğunu gösteren çizelge](docs/ekranlar/ana-sayfa.jpg) | ![Hizmetler sayfası: türlere ayrılmış fiyat listesi, solda hizmetin fotoğrafı, sağda seçilen hizmetler ve toplam](docs/ekranlar/hizmetler.jpg) |

| Randevu al (müşteri) | Randevularım (müşteri) |
|---|---|
| ![Randevu ekranı: solda hizmetler, ortada çalışanlar ve haftanın boş saatleri, sağda özet ve müşteri bilgileri](docs/ekranlar/randevu-al.jpg) | ![Randevularım: sıradaki randevu büyük kartta, altında yaklaşan ve geçmiş randevular](docs/ekranlar/randevularim.jpg) |

| Takvimim (çalışan) | Salon yönetimi (yönetici) |
|---|---|
| ![Çalışanın haftalık takvimi: bugünün sütunu ve şu anki saat işaretli, randevular saatine göre yerleşmiş, sağda seçilen randevunun ayrıntısı](docs/ekranlar/calisan-takvimi.jpg) | ![Yönetim ekranı: çalışan listesi ve seçilen çalışanın verdiği hizmetler](docs/ekranlar/salon-yonetimi.jpg) |

---

## 1. Grup üyeleri ve görev paylaşımı

| Öğrenci no | Ad soyad | Sorumluluk alanı |
|---|---|---|
| 1230505006 | Ömer Abalı | Randevu kuralları, uygunluk hesabı ve eşzamanlı onay |
| 1230505060 | Murat Aydoğan | Veritabanı, örnek veriler ve yönetici paneli |
| 1230505031 | Kerem Yıldız | Oturum ve roller, müşteri kayıtları, çalışan takvimi |

**Ömer Abalı — randevu kuralları ve eşzamanlılık**
- `Services/AvailabilityService.cs`: 30 dakikalık başlangıç ızgarası, 09:00–19:00 salon saati, çalışma aralığına sığma, çakışma ve geçmiş saat kuralları.
- `Services/ScheduleService.cs`: çalışma aralıkları, dolu saatler ve aktif randevulardan günün ve haftanın boş saatleri; çalışanın ilk boş saati ve "Fark etmez" için en erken boş çalışan.
- `Services/BookingService.cs`, `Services/AppointmentCodes.cs`: onay anında sunucuda yeniden denetim, serileştirilebilir işlem, `ScheduleVersion` eşzamanlılık belirteci, benzersiz randevu kodu.
- `Services/BookingStateService.cs`: geçici seçimlerin sayfalar arasında taşınması.
- `/appointments/new`, `AppointmentCalendar`, `AppointmentSummary`; ana sayfadaki hizmet, çalışan ve gün araması ile günün boş saatleri (`DayBoard`).
- Testler: `AvailabilityTests`, `BookingTests`, `BookingScreenTests`, `ScheduleTests`.

**Murat Aydoğan — veritabanı ve yönetici paneli**
- `Data/`: varlıklar, `AppDbContext` (ilişkiler, benzersiz indeksler), `Data/Migrations`.
- `Data/Seed/DbSeeder.cs` ve `Data/Seed/*.json`: hizmet, çalışan, çalışma saati, dolu saat, hesap ve örnek randevular.
- `Services/CatalogService.cs`, `Services/AdminSalonService.cs`.
- `/admin/salon` ve `Components/Admin/` (ServiceEditor, SkillsEditor, WorkingHoursEditor, BusySlotEditor); `/services`, `ServiceSelector`, `EmployeeSelector`.
- `docs/veritabani-iliskileri.svg`: veritabanı ilişki diyagramı.
- Testler: `AdminTests`, `SeedTests`.

**Kerem Yıldız — oturum, roller ve kayıt erişimi**
- ASP.NET Core Identity: `Components/Account/` (giriş, kayıt, çıkış, erişim reddi), roller, `AppClaimsPrincipalFactory`, `ReturnUrls`.
- `Services/CurrentUser.cs`, `Services/CustomerAppointmentService.cs`, `Services/StaffCalendarService.cs`: sunucu tarafında rol ve sahiplik denetimi.
- `/my-appointments`, `/my-appointments/{kod}`, `/staff/calendar`, `/staff/appointments/{kod}`; `CustomerForm`, `AppointmentRecord`, `StatusBadge`.
- Testler: `AccessTests`, `ReturnUrlTests`.

**Ortak:** kabul senaryolarının denenmesi, bu doküman ve anlatım videosu.

---

## 2. SDK ve veritabanı bilgileri

| Konu | Kullanılan |
|---|---|
| Platform | Blazor Web App, .NET 9 (`net9.0`), etkileşimli sunucu (Interactive Server) çizimi |
| SDK | .NET SDK 9.0.318 ile geliştirildi ve test edildi (herhangi bir .NET 9 SDK yeterli) |
| Veritabanı | SQLite, dosya: `KuaforRandevu/App_Data/kuafor.db` (sunucu kurulumu gerekmez) |
| ORM | Entity Framework Core 9.0.23, code-first migration (`Data/Migrations`) |
| Kimlik | ASP.NET Core Identity 9.0.23, çerez oturumu ve roller |
| Test | xUnit 2.9.3; her test kendi geçici SQLite dosyasında gerçek migration ile çalışır |

**Veritabanı kurulumu kendiliğinden yapılır.** Uygulama ilk açılışta:
1. `App_Data` klasörünü oluşturur,
2. `Data/Migrations` içindeki migration'ı uygular (`Database.MigrateAsync`),
3. hizmet tablosu boşsa `Data/Seed/*.json` dosyaları ve `DbSeeder` ile örnek verileri yükler.

Sonraki açılışlarda yalnızca var olan kayıtlar okunur; örnek veriler yeniden yüklenmez. Bağlantı dizesi `KuaforRandevu/appsettings.json` içinde `ConnectionStrings:Kuafor` anahtarındadır.

**Tablolar ve ilişkiler**

![Veritabanı ilişki diyagramı: 10 tablo, 11 ilişki ve kayıtların hangi kullanıcıya ait olduğu](docs/veritabani-iliskileri.svg)

Diyagram [`docs/veritabani-iliskileri.svg`](docs/veritabani-iliskileri.svg) dosyasındadır ve tarayıcıda açılabilir. Kırmızı çizgiler kaydın kime ait olduğunu gösterir:
- **Müşteri:** `Appointments.CustomerId` → `AspNetUsers.Id`
- **Çalışan:** `Appointments.EmployeeId` → `Employees.Id`, `Employees.UserId` → `AspNetUsers.Id`

| Tablo | İçerik ve ilişki |
|---|---|
| `Services` | Hizmet adı (benzersiz), kategori, süre, ücret, aktiflik |
| `Employees` | Çalışan; `UserId` ile en fazla bir çalışan hesabına bağlanır (benzersiz) |
| `EmployeeServices` | Çalışan–hizmet çoktan çoğa ilişkisi (çalışanın verebildiği hizmetler) |
| `WorkingHours` | Çalışanın gün bazlı çalışma aralıkları (mola iki aralık olarak tutulur) |
| `BusySlots` | Çalışanın kapalı/dolu saatleri |
| `Appointments` | Randevu: benzersiz `Code`, müşteri (`AspNetUsers`), çalışan, başlangıç/bitiş, toplam süre ve ücret, durum (Aktif/Tamamlandı/İptal), oluşturma/iptal/tamamlanma zamanı |
| `AppointmentLines` | Randevunun hizmet satırları: hizmet adı, süre ve ücret **onay anındaki değerle** kopyalanır |
| `AspNetUsers`, `AspNetRoles`, … | Identity tabloları; roller `Musteri`, `Calisan`, `Yonetici` |

Müşteri, çalışan ve yönetici ekranları aynı veritabanını kullanır; bir ekranda yapılan değişiklik diğerlerinde görünür.

---

## 3. Çalıştırma adımları

### Yapay zekâ aracıyla kurulum ve SQLite

Bu bölüm, projeyi bir yapay zekâ kodlama aracına (agent) verenler içindir; adımlar elle de aynen izlenebilir.

**SQLite için ayrı bir kurulum yoktur.** Veritabanı motoru `Microsoft.EntityFrameworkCore.Sqlite` NuGet paketiyle gelir ve ilk derlemede kendiliğinden iner. SQL Server, Docker, `sqlite3` programı ya da bağlantı dizesi ayarı gerekmez. Tabloları ve örnek verileri uygulama ilk açılışta kendisi kurar; `dotnet ef database update` çalıştırmak ya da `.db` dosyasını elle oluşturmak gerekmez.

1. .NET 9 SDK'yı denetle. Listede `9.0.` ile başlayan bir satır olmalı:

   ```powershell
   dotnet --list-sdks
   ```

2. Yoksa kullanıcının onayıyla kur, sonra terminali kapatıp yeniden aç (Windows; diğer sistemlerde [indirme sayfası](https://dotnet.microsoft.com/download/dotnet/9.0)):

   ```powershell
   winget install --id Microsoft.DotNet.SDK.9 -e
   ```

3. `KuaforRandevu.sln` dosyasının bulunduğu klasörde uygulamayı başlat. Komut uygulama açık kaldığı sürece bitmez; arka planda ya da ayrı bir terminalde çalıştır:

   ```powershell
   dotnet run --project KuaforRandevu
   ```

4. Kurulumu doğrula:
   - İlk açılışta günlükte `Örnek veriler yüklendi: 36 hizmet, 16 çalışan, 5 hesap.` satırı görünür.
   - `KuaforRandevu/App_Data/kuafor.db` dosyası oluşur.
   - `http://localhost:5124` açılır ve 4. bölümdeki `musteri1`, `calisan1` ve `yonetici` hesaplarıyla giriş yapılır.

| Sorun | Çözüm |
|---|---|
| `dotnet` komutu bulunamıyor | SDK kurulu değil ya da terminal kurulumdan önce açılmış; 1. ve 2. adım |
| `NETSDK1045` hatası | Kurulu SDK 9'dan eski; 2. adım |
| Paketler inmiyor (`NU1301`) | İlk derleme internet ister; bağlantıyı denetleyip yeniden çalıştır |
| `address already in use` | Uygulama zaten açık. Onu kapat ya da komutun sonuna `--urls http://localhost:5200` ekle ve bu adresi aç |
| Derlemede dosya kilitli (`MSB3027`) | Çalışan uygulamayı `Ctrl+C` ile kapatıp yeniden başlat |
| `no such table` ya da bozuk veritabanı | Uygulamayı kapat, `dotnet run --project KuaforRandevu -- --reset-db` |

**Araç için kurallar**
- `--reset-db` o bilgisayardaki bütün kayıtları (açılan hesaplar ve alınan randevular) siler. Kullanıcıya sormadan çalıştırma.
- Projede `package.json` yoktur; `npm` komutları kullanılmaz.
- `App_Data` klasörünü depoya ekleme. Her bilgisayarın veritabanı ayrıdır, kayıtlar bilgisayarlar arasında eşitlenmez.
- Veri modelini değiştirirsen tabloyu elle düzenleme, bu bölümün sonundaki komutla yeni migration ekle; uygulama onu sonraki açılışta uygular.
- Kod değişikliğinden sonra `dotnet test` çalıştır.

### Elle çalıştırma

Gereksinim: [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0); ilk derlemede NuGet paketleri indirildiği için internet bağlantısı gerekir. İsteğe bağlı: Visual Studio 2022 (17.12 veya üstü) ya da VS Code ve C# Dev Kit.

Kod GitHub'dan alınacaksa (git yoksa depo sayfasında **Code → Download ZIP** da olur):

```powershell
git clone https://github.com/omerabali/blazor.git
```

```powershell
cd blazor
```

Kök klasörde (`KuaforRandevu.sln` ile aynı yerde):

```powershell
dotnet run --project KuaforRandevu
```

Tarayıcıda `http://localhost:5124` açılır. Visual Studio'da `KuaforRandevu.sln` açılıp `KuaforRandevu` projesi `http` profiliyle başlatılabilir.

Giriş için 4. bölümdeki deneme hesapları, adım adım denemek için 5. bölümdeki senaryolar kullanılabilir. Kimin hangi dosyalardan sorumlu olduğu 1. bölümdedir.

Veritabanını silip örnek verilerle baştan kurmak için (deneme kayıtları silinir):

```powershell
dotnet run --project KuaforRandevu -- --reset-db
```

Var olan kayıtları silmeden takvime 40 müşteri ve randevularını eklemek için (yeni kurulumda kendiliğinden eklenir, ikinci çalıştırmada bir şey değişmez):

```powershell
dotnet run --project KuaforRandevu -- --fill-calendar
```

Veritabanının içine bakmak için `KuaforRandevu/App_Data/kuafor.db` dosyası [DB Browser for SQLite](https://sqlitebrowser.org) ile açılabilir (`Browse Data` sekmesi).

Ekipteki kayıtların bir kopyası `docs/veritabani/kuafor.db` dosyasındadır; kişisel e-posta, telefon ve şifre bilgisi çıkarılmıştır. Uygulama bu dosyayı kendisi okumaz. Aynı kayıtlarla başlamak için uygulamayı kapatıp şu komutları çalıştırın (o bilgisayardaki kayıtların yerine geçer):

```powershell
New-Item -ItemType Directory -Force KuaforRandevu\App_Data
Remove-Item KuaforRandevu\App_Data\kuafor.db-*
Copy-Item docs\veritabani\kuafor.db KuaforRandevu\App_Data\
```

Otomatik testler:

```powershell
dotnet test
```

Yeni bir migration eklemek gerekirse (yalnızca geliştirme için):

```powershell
dotnet tool restore
```

```powershell
dotnet tool run dotnet-ef migrations add YeniMigration --project KuaforRandevu --output-dir Data/Migrations
```

HTTPS ile çalıştırmak için `dotnet run --project KuaforRandevu --launch-profile https` (adres `https://localhost:7090`, geliştirme sertifikası gerekir).

---

## 4. Deneme hesapları

Bilgilerin tamamı kurgusaldır. Uygulamanın hiçbir ekranında gösterilmez, yalnızca bu belgede yazar. Kullanıcı adı ya da e-posta ile giriş yapılabilir.

| Rol | Kullanıcı adı | Şifre | Ad soyad | Not |
|---|---|---|---|---|
| Yönetici | `yonetici` | `Yonetici123!` | Gizem Ateş | `/admin/salon` |
| Çalışan | `calisan1` | `Calisan123!` | Ayşe Yılmaz | Çalışan kaydı 1'e bağlı, `/staff/calendar` |
| Çalışan | `calisan2` | `Calisan123!` | Mehmet Demir | Çalışan kaydı 2'ye bağlı |
| Müşteri | `musteri1` | `Musteri123!` | Deniz Tunç | `deniztunc.atolye@gmail.com`, 5551112233 |
| Müşteri | `musteri2` | `Musteri123!` | Ozan Ekinci | `ozanekinci.atolye@hotmail.com`, 5554445566 |

- `/Account/Register` ile yeni müşteri hesabı açılabilir (rol: Müşteri). Ad soyad yalnızca harflerden oluşur, e-posta yalnızca gmail.com veya hotmail.com olabilir (büyük-küçük harf fark etmez), telefon 5 ile başlayan 10 rakamdır, şifre en az 8 karakter ve büyük harf, küçük harf, rakam, sembol içerir.
- Art arda 5 hatalı şifre girilirse hesap 5 dakika kilitlenir.

**Örnek veriler** (`--reset-db` sonrası):
- 36 hizmet, 5 kategori (Saç 11, Renk 7, Sakal 5, Bakım 4, El ve cilt 9).
- 16 çalışan, 140 çalışan–hizmet eşleşmesi; her çalışanın haftalık çalışma saatleri var (izin günü, molalı vardiya, 10:00'da başlayan ve 17:00'de biten vardiyalar).
- 396 dolu saat, 16 çalışana ve 112 güne yayılmış. Dolu saatler uygulamanın kurulduğu tarihe tam hafta kaydırılarak yerleştirilir; böylece haftanın günleri korunur ve bugünün çevresinde her zaman veri olur.
- 6 örnek randevu (`KFR-7H2MQX` … `KFR-B8ZT5K`): tamamlanmış, başlamış ve tamamlanmayı bekleyen, iptal edilmiş ve ileri tarihli kayıtlar. İki müşterinin ve iki çalışan hesabının takviminde kayıt vardır.
- 40 müşteri (`customers.json`) ve bütün ekibe yayılmış, bir hafta öncesinden on gün sonrasına kadar yaklaşık 165 randevu. Bu müşterilerin şifresi yoktur, giriş yapamazlar. 5. bölümdeki sonuçlar bu kayıtlar eklenmeden önce alındığı için takvimdeki sayılar farklı görünebilir.

---

## 5. Kabul senaryoları ve gözlenen sonuçlar

Deneme tarihi: **25 Aralık 2026 (Cuma), 09:41–09:46**, yeni kurulan bir veritabanında. Randevu kodları rastgele üretilir ve örnek veriler kurulum tarihine göre yerleşir; başka bir tarihte denendiğinde kodlar, günler ve boş saat sayıları farklı olur, adımlar aynıdır.

**İki ayrı oturum nasıl açılır?** Aynı tarayıcının sekmeleri çerezleri paylaşır. İkinci oturum için başka bir tarayıcı ya da gizli pencere kullanın veya uygulamayı `http://127.0.0.1:5124` adresinden açın (tarayıcı `localhost` ve `127.0.0.1` için ayrı çerez tutar). Denemede her hesap ayrı bir tarayıcı oturumunda açıldı.

### Senaryo 1 — Geçerli randevu

**Hesaplar:** musteri1 (Deniz Tunç); kontrol için calisan1 (Ayşe Yılmaz)

| Adım | Gözlenen sonuç |
|---|---|
| musteri1 ile giriş → Hizmetler → "Saç Kesimi" (30 dk, 450 ₺) ve "Fön" (30 dk, 250 ₺) satırlarında "+" düğmesi | Sağdaki "Seçtiklerim" paneli: 2 hizmet, 1 sa, 700 ₺ |
| "Çalışan ve saat seç" | 16 çalışandan yalnızca iki hizmeti birlikte verebilen 6 çalışan listelendi |
| Ayşe Yılmaz → 28 Aralık Pazartesi | 60 dakikalık randevu için 14 boş başlangıç: ilki 09:00, sonuncusu 18:00. 18:30 listelenmedi (bitiş 19:00'ı geçerdi); Ayşe'nin 11:00–13:00 randevusuyla çakışan saatler de yok |
| 10:00 seçildi | Özet: 28 Aralık Pazartesi 10:00–11:00, toplam 1 sa, 700 ₺; ad, telefon ve e-posta profilden geldi |
| "Randevuyu oluştur" | "Randevunuz oluşturuldu. Kodunuz **KFR-S373JL**". Ayrıntıda Saç Kesimi 30 dk 450 ₺, Fön 30 dk 250 ₺, toplam 1 sa 700 ₺ |
| calisan1 ile `/staff/calendar`, sonraki hafta | 28 Aralık 10:00–11:00 "Saç Kesimi, Fön", Deniz Tunç; seçilince sağdaki panelde KFR-S373JL |
| Uygulama durduruldu, `--reset-db` **olmadan** yeniden başlatıldı | Günlük: "No migrations were applied. The database is already up to date."; örnek veriler yeniden yüklenmedi. KFR-S373JL ayrıntısı ve Ayşe Yılmaz'ın takvimi aynı bilgilerle geldi; önceden tamamlanan KFR-K9T4WB "Tamamlandı" olarak kaldı |

Sonuç: **Başarılı.** Otomatik test: `BookingTests.Gecerli_randevu_benzersiz_kod_ve_onay_anindaki_sure_ucretle_kaydedilir`.

### Senaryo 2 — Çakışan saatler (iki ayrı oturum)

**Hesaplar:** musteri1 (oturum A), musteri2 (oturum B)

| Adım | Gözlenen sonuç |
|---|---|
| B: musteri2 → Saç Kesimi → Ayşe Yılmaz → 28 Aralık → 15:00 (15:00–15:30); onaya basılmadı | 14 boş saat var; musteri1'in aldığı 10:00 ve 10:30 bu oturumda listede yok |
| A: musteri1 → Saç Boyama (90 dk, 1.400 ₺) → Ayşe Yılmaz → 28 Aralık → 14:00 (14:00–15:30); onaya basılmadı | İki seçim 15:00–15:30 arasında çakışıyor; iki ekranda da saat hâlâ boş görünüyor |
| Önce A, hemen ardından B "Randevuyu oluştur" | A: "Kodunuz **KFR-35UY9D**". B: "**Bu saat az önce doldu. Takvim güncellendi; başka bir saat seçin.**" 15:00 listeden kalktı, boş saat 14'ten 11'e indi. Veritabanına yalnızca A'nın randevusu yazıldı |
| A: KFR-35UY9D ayrıntısı → "Randevuyu iptal et" → "İptali onayla" | "Randevu iptal edildi. Bu saat yeniden seçilebilir." Kayıt silinmedi: durum "İptal edildi", kayıt geçmişinde oluşturma ve iptal zamanı |
| B: Ayşe Yılmaz yeniden seçildi | Boş saat 11'den 14'e çıktı; 15:00 yeniden listede |
| B: 15:00 → "Randevuyu oluştur" | "Kodunuz **KFR-97WNLV**". Ayşe Yılmaz'ın takviminde 15:00 randevusu, altındaki "İptal edilenler" listesinde 14:00–15:30 KFR-35UY9D birlikte görünüyor |

Sonuç: **Başarılı.** Otomatik testler: `BookingTests.Ayni_saate_eszamanli_iki_onaydan_yalnizca_biri_basarili_olur` (iki oturum aynı saati `Task.WhenAll` ile gerçekten aynı anda onaylar, beş farklı saat için her seferinde yalnızca biri kaydedilir), `BookingTests.Mevcut_10_00_11_30_randevusu_varken_11_00_reddedilir_11_30_kabul_edilir`, `AccessTests.Iptal_kaydi_gecmiste_tutar_ve_saati_bosaltir`.

### Senaryo 3 — Çalışan takvimi

**Hesap:** calisan1 (Ayşe Yılmaz)

| Adım | Gözlenen sonuç |
|---|---|
| calisan1 ile giriş | Doğrudan `/staff/calendar` açıldı. 21–27 Aralık haftasında yalnızca Ayşe Yılmaz'ın randevuları ve kapalı saatleri var; Pazar "İzinli". Özet: 0 yaklaşan, 1 tamamlanmayı bekliyor, 0 tamamlandı. Mehmet Demir'in kayıtları (ör. KFR-W4GF7Y) takvimde yok |
| 24 Aralık 14:00 KFR-K9T4WB (başlamış, aktif) → "Tamamlandı" | "Randevu tamamlandı olarak işaretlendi." Özet: 0 tamamlanmayı bekliyor, 1 tamamlandı. İleri tarihli KFR-S373JL seçildiğinde "Tamamlandı" düğmesi çıkmadı |
| Adres çubuğundan `/staff/appointments/KFR-W4GF7Y` (Mehmet Demir'in kaydı) | HTTP 403: "Bu randevu size ait değil. KFR-W4GF7Y kodlu randevu başka bir çalışanın takviminde, bu yüzden gösterilmiyor." Tamamlama düğmesi yok. Sunucu günlüğü: `Yetkisiz erişim engellendi: calisan1 çalışanı başka bir çalışanın KFR-W4GF7Y randevusunu açmak istedi.` |
| `/staff/appointments/KFR-R6VC2J` (Ayşe'nin iptal edilmiş kaydı) | "İptal edilmiş randevu tamamlanamaz. Kayıt geçmişte kalır, saat yeniden açılmıştır." |
| calisan1 ile `/admin/salon` | "403, erişim reddedildi. Bu sayfa için yetkiniz yok." |

Sonuç: **Başarılı.** Otomatik testler: `AccessTests.Calisan_zamani_gelmis_aktif_kendi_randevusunu_tamamlar` (başka çalışan: reddedilir ve kayıt değişmez; başlamamış, iptal edilmiş ya da zaten tamamlanmış randevu: reddedilir), `AccessTests.Calisan_yalnizca_kendi_takvimini_gorur`.

### Senaryo 4 — Kayıt erişimi

**Hesaplar:** musteri1 (kaydın sahibi), musteri2 (ikinci kullanıcı)

| Adım | Gözlenen sonuç |
|---|---|
| musteri2 oturumunda adres çubuğuna `/my-appointments/KFR-S373JL` (musteri1'in randevusu) | HTTP 403: "Bu randevu size ait değil. KFR-S373JL kodlu randevu başka bir müşteriye ait, bu yüzden gösterilmiyor." Sayfada müşteri bilgisi ve iptal düğmesi yok; kayıt musteri2'nin listesinde de yok. Sunucu günlüğü: `Yetkisiz erişim engellendi: musteri2 kullanıcısı başka bir müşterinin KFR-S373JL randevusunu açmak istedi.` |
| Değiştirme denemesi | Arayüz başkasının kaydı için işlem göstermez; iptal servisi sahipliği sunucuda yeniden denetler. Otomatik testte musteri2'nin iptal isteği `Forbidden` döndü, kayıt "Aktif" kaldı |
| musteri1 oturumunda KFR-S373JL | Kayıt değişmemiş: 28 Aralık 10:00–11:00, 700 ₺, iptal edilebilir |
| Oturum açmadan `/appointments/new` | Giriş sayfasına yönlendirdi; girişten sonra aynı sayfaya döndü |

Sonuç: **Başarılı.** Otomatik testler: `AccessTests.Musteri_baskasinin_kaydini_okuyamaz_ve_iptal_edemez`, `AccessTests.Yonetici_olmayan_salon_ayarlarini_degistiremez`, `BookingTests.Yalnizca_musteri_rolu_randevu_alabilir`.

### Ek denetimler

- **Ana sayfadan randevu:** oturum açmadan Saç Boyama, Ayşe Yılmaz ve 28 Aralık seçildi; seçim değiştikçe altındaki çizelge yenilendi. 14:00'e basılınca giriş sayfası açıldı. Girişten sonra randevu ekranı aynı hizmet, çalışan, gün ve 14:00–15:30 seçili olarak geldi (`BookingScreenTests.Defterden_secilen_saat_taslaga_yazilir`, `BookingScreenTests.Taslak_giris_sayfasina_gidip_donunce_kaybolmaz`).
- **Yönetici, hizmet arama:** arama kutusuna "SAC KESIMI" yazılınca "Çocuk Saç Kesimi" ve "Saç Kesimi" listelendi; büyük-küçük harf ve Türkçe karakter farkı aramayı etkilemez (`ScheduleTests.Arama_buyuk_kucuk_harfe_ve_turkce_karaktere_takilmaz`).
- **Yönetici, fiyat değişikliği:** Saç Kesimi ücreti 450 ₺'den 500 ₺'ye çıkarıldı. Mesaj: "… güncellendi. Mevcut randevular onay anındaki süre ve ücretle kalır." Yeni randevuda ücret 500 ₺ görünürken daha önce alınan KFR-S373JL ayrıntısında Saç Kesimi 450 ₺ olarak kaldı (`AdminTests.Fiyat_degisikligi_mevcut_randevuyu_etkilemez`).
- **Yönetici, kapalı saat:** Ayşe Yılmaz için 28 Aralık'ta aktif randevunun bulunduğu 10:00–11:00 aralığını kapatma denemesi "Bu aralıkta 1 aktif randevu var…" mesajıyla reddedildi; boş 17:00–18:00 aralığı kapatıldı ve bu saatler müşteri takviminden çıktı (`AdminTests.Kapali_saat_aktif_randevuyla_cakisamaz`).
- **Yönetici, çalışma saati ve kapalı saat formları:** Çarşamba 15:00–10:00 ve Perşembe 18:00–19:00 molası girilip kaydedilmek istendiğinde "Bitiş, başlangıçtan sonra olmalı." ve "Mola, çalışma bitmeden sona ermeli." uyarıları ilgili saatin altında çıktı, o alanların çerçevesi kırmızı oldu ve kayıt yapılmadı. Saat düzeltilince ya da gün izinli yapılınca uyarı kalktı. Kapalı saat formu da 13:00–12:00 aralığında uyarıyı "Bitiş" alanının altında gösterdi (`AdminTests.Calisma_saati_hatasi_yalnizca_ilgili_alanda_gosterilir`, `AdminTests.Kapali_saat_formunda_ters_aralik_bitis_alaninda_gosterilir`).
- **Kayıt formu doğrulaması:** "Al", "deneme@ornek.com", "0555" girildiğinde sırasıyla "Ad soyad 3 ile 80 karakter arasında olmalı.", "E-posta yalnızca gmail.com veya hotmail.com olabilir.", "5 ile başlayan 10 rakam girin." uyarıları çıktı.
- **Hesap kilidi:** calisan2 için 5 hatalı şifreden sonra "Çok sayıda hatalı deneme yapıldı. Hesap 5 dakika kilitlendi…" göründü; kilit süresince doğru şifre de kabul edilmedi.
- **Bilinmeyen adres:** `/yok-boyle-bir-sayfa` → HTTP 404 ve Türkçe "Bu adreste bir sayfa yok." sayfası.
- **Ekran genişlikleri:** bütün sayfalar 320 ile 1920 piksel arasında sekiz genişlikte ölçüldü; hiçbirinde yatay taşma yok. Bilgisayarda hizmetler, haftanın boş saatleri ve özet yan yana durur. Dar ekranda bunlar alt alta gelir, çalışan takvimi gün gün açılır, yönetici tablolarının satırları alt alta dizilen kayıtlara dönüşür.
- **Okunabilirlik ve klavye:** yazıların kontrastı bütün sayfalarda ölçüldü; WCAG AA sınırının (küçük yazıda 4,5:1, büyük yazıda 3:1) altında kalan yok. Hizmet seçmekten iptale kadar bir randevu yalnızca klavyeyle denendi: odaktaki öge çerçeveyle belli olur, saat seçilince "Devam et" ile doğrudan özete geçilir, kaybolan bir düğmenin odağı sıradaki ögeye geçer, pencereler Esc ile kapanır.

---

## 6. Otomatik testler

`dotnet test` → **123 test, 123 başarılı** (yaklaşık 20 saniye). Testler gerçek servisleri, gerçek migration ile oluşturulan geçici SQLite veritabanları üzerinde çalıştırır.

| Test sınıfı | Kapsadığı kurallar |
|---|---|
| `AvailabilityTests` | 10:00–11:30 örneği (11:00 red, 11:30 kabul), 30 dakikalık ızgara, salon saatleri, tek çalışma aralığına sığma, geçmiş saat, saat durumları (Uygun/Dolu/Geçti/Kapalı), çalışanın tüm hizmetleri vermesi |
| `BookingTests` | Benzersiz kod ve onay anındaki süre/ücret, eşzamanlı iki onaydan yalnızca birinin başarısı, aynı müşterinin aynı saate ikinci randevu alamaması, en fazla bir yıl sonrası, ad ve e-posta kuralları, fiyat değişince yeniden onay, pasif hizmet ve yetkisiz çalışan, mola/izin/kapalı saat, geçmiş saat, yalnızca müşteri rolü, sunucuda müşteri bilgisi doğrulaması, hatalı hizmet seçimi |
| `AccessTests` | İptalin geçmişte kalması ve saati boşaltması, başkasının kaydını okuma/iptal etme yasağı, başlamış randevunun iptal edilememesi, çalışanın yalnızca kendi takvimi, tamamlama kuralları, aynı anda gelen iptal ve tamamlamadan yalnızca birinin işlenmesi, yönetici olmayanların salon ayarlarını değiştirememesi |
| `AdminTests` | Fiyat değişikliğinin eski randevuyu etkilememesi, hizmet formu doğrulaması ve benzersiz ad, pasif hizmetin katalogdan çıkması, yetkinlik güncellemesi, kapalı saat kuralları, çalışma saati doğrulaması, saat hatasının yalnızca ilgili form alanında gösterilmesi, yönetici kaydının aynı anda alınan randevuyla çarpışmaması, kuruşlu ücretin gösterimi |
| `ScheduleTests` | Haftanın yedi gününün boş saatleri ve boş saati olmayan günün nedeni, bir randevunun yalnızca o çalışanın saatini kapatması, "Fark etmez" seçilince en erken boş çalışanın bulunması, çalışanın ilk boş saati, son başlangıç geçince takvimin yarından başlaması, gün adlarının ve telefon numarasının gösterimi, hizmet aramasının Türkçe karaktere takılmaması |
| `BookingScreenTests` | Randevu ekranı ve ana sayfadaki çizelge: takvimde yalnızca boş saatlerin düğme olması, seçilen randevunun bitişine kadar tek blok olması, ilk haftadan geriye gidilememesi, yalnızca seçilen hizmetlerin tamamını veren çalışanların ilk boş saatleriyle listelenmesi, ana sayfada basılan saatin randevu ekranına taşınması, en çok sekiz hizmet, özetin bitiş saatini ve toplamı yazması, girişe gidip dönünce seçimlerin kaybolmaması, hesap değişince öncekinin seçiminin görünmemesi, görselsiz hizmette türün fotoğrafı, çalışan değişince saatin bırakılması |
| `SeedTests` | En az 10 hizmet, 4 çalışan, günlere yayılmış dolu saatler, 2 müşteri + 1 çalışan + 1 yönetici hesabı, örnek randevuların kurallara uyması; kurulum haftanın hangi günü yapılırsa yapılsın aynı sonuç |
| `ReturnUrlTests` | Girişten sonra yalnızca uygulama içi adreslere dönülmesi (açık yönlendirme engeli) |

---

## 7. Uygulamanın yapısı

```
KuaforRandevu/
  Components/
    Pages/        Home, Services, NewAppointment, MyAppointments, AppointmentDetail,
                  Staff/StaffCalendarPage, Staff/StaffAppointment, Admin/AdminSalon, Team, Salon, NotFound
    Shared/       ServiceSelector, EmployeeSelector, AppointmentCalendar, AppointmentSummary, CustomerForm,
                  DayBoard, SlotBand, StepMark, AppointmentRecord, StatusBadge, AccessDeniedNotice,
                  TimeSelect, EditContextExtensions, Portrait, SalonGallery, Brand, Icon
    Admin/        ServiceEditor, SkillsEditor, WorkingHoursEditor, BusySlotEditor
    Account/      Login, Register, AccessDenied, çıkış uç noktası, Identity yardımcıları
    Layout/       MainLayout, NavMenu (role göre menü)
  Data/           Varlıklar, AppDbContext, Migrations, Seed (DbSeeder + JSON)
  Models/         Ekran ve form modelleri (CustomerInfo, AppointmentSelection, BookingRequest …)
  Services/       İş kuralları ve veri erişimi
KuaforRandevu.Tests/  xUnit testleri
docs/                 Veritabanı ilişki diyagramı ve ekran görüntüleri
```

| İstenen sayfa | Rol | Açıklama |
|---|---|---|
| `/services` | Herkes | Türlere ayrılmış, fotoğraflı fiyat listesi; kategori filtresi, çoklu seçim, toplam süre ve ücret |
| `/appointments/new` | Müşteri | Hizmetler, çalışan, haftanın boş saatleri, özet ve bilgiler tek ekranda; onay |
| `/my-appointments` | Müşteri | Yalnızca kendi kayıtları; sıradaki randevu en üstte, filtreler, iptal, tam kayıt sayfası |
| `/staff/calendar` | Çalışan | Kendi haftası saat saat, kapalı saatler, seçilen randevunun ayrıntısı, tamamlama |
| `/admin/salon` | Yönetici | Hizmetler (arama ve kategori filtresi); çalışan yetkinlikleri, çalışma saatleri, kapalı saatler |

- Uygulama sayfaları etkileşimli sunucu modunda çalışır; Identity çerezini yazabilmek için giriş/kayıt sayfaları statik sunucu çizimidir.
- Veri girilen bütün formlar (giriş, kayıt, müşteri bilgileri, hizmet, çalışma saatleri, kapalı saat) `EditForm`, `DataAnnotationsValidator` ve `ValidationMessage` kullanır; hata ilgili alanın altında çıkar. Kurallar form modellerindedir ve sunucu kayıt anında aynılarını yeniden çalıştırır. Çalışma saatleri formunda yedi günlük bir liste düzenlenir; `DataAnnotationsValidator` listeleri kendiliğinden gezmediği için satırlar `EditContextExtensions` ile tek tek denetlenir.
- Veri erişimi `IDbContextFactory<AppDbContext>` ile her işlem için kısa ömürlü `DbContext` açarak yapılır.
- **Arayüz:** önce bilgisayar ekranı için kuruldu. Zemin beyaz, ana renk koyu yeşil. Yeşil, boş saatleri ve seçileni; bal sarısı bugünü, şu anı ve randevuyu bir sonraki adıma taşıyan düğmeyi gösterir. Ana sayfada hizmet, çalışan ve gün seçilir; altındaki çizelge o gün kimde hangi saatin boş olduğunu gösterir ve basılan saat bütün seçimlerle randevu ekranına taşınır. Randevu ekranında hizmetler, haftanın boş saatleri ve özet yan yanadır. Art arda gelen boş saatler tek bir bant olur; boş saati olmayan günün altında nedeni yazar (dolu, izinli, geçti). Çalışan takviminde randevular saatine ve süresine göre yerleşir; bugünün sütunu ve şu anki saat işaretlidir.
- Renk, yazı ve boşluk ölçüleri `wwwroot/css/app.css` başındaki değişkenlerdedir; her bileşenin kendi biçimi yanındaki `.razor.css` dosyasındadır.
- Geçici seçimler (hizmetler, çalışan, gün, saat) kapsamlı `BookingStateService` ve sekmeye özel `ProtectedSessionStorage` içinde tutulur. Seçim onu yapan hesaba bağlıdır, aynı sekmede başka biri giriş yaparsa görünmez; randevu, iptal ve tamamlama gibi kalıcı kayıtlar yalnızca veritabanına yazılır.

---

## 8. İş kuralları ve sunucu denetimleri

- Başlangıçlar 30 dakikada bir; salon 09:00–19:00 açık, randevunun bitişi 19:00'ı geçemez.
- Randevunun tamamı çalışanın tek bir çalışma aralığına sığmalıdır (mola ve izin günleri dahil).
- Çakışma kuralı: `yeniBaşlangıç < mevcutBitiş` ve `yeniBitiş > mevcutBaşlangıç`. Aktif randevular ve kapalı saatler dikkate alınır, iptal edilenler alınmaz. Örnek: 10:00–11:30 randevusu varken 11:00 reddedilir, 11:30 kabul edilir.
- Bir müşterinin iki aktif randevusu, çalışanlar farklı olsa da aynı saatlere denk gelemez; onayda hangi randevuyla çakıştığı yazılır.
- Geçmiş saat seçilemez; en fazla bir yıl sonrasına randevu alınır. Çalışan seçilen hizmetlerin tamamını vermelidir; pasif hizmet seçilemez.
- **Onay anında sunucu her şeyi yeniden denetler:** hizmetlerin aktifliği, güncel süre ve ücret (değiştiyse kullanıcı yeni toplamı onaylar), çalışanın yetkinliği, saatin hâlâ uygun olması ve müşteri bilgileri.
- **Eşzamanlılık:** onay `Serializable` işlem içinde yapılır (SQLite'ta yazma kilidi alınır). Çalışanın `ScheduleVersion` alanı eşzamanlılık belirtecidir; her yeni randevuda ve yöneticinin o çalışan için yaptığı her değişiklikte artar. Araya başka bir kayıt girerse işlem geri alınır ve güncel veriyle yeniden denenir (toplam en fazla üç deneme). Saat artık doluysa kullanıcıya "Bu saat az önce doldu" denir. Randevu kodunda benzersiz indeks vardır.
- İptal, tamamlama ve yöneticinin çalışan takvimi değişiklikleri de aynı türden işlem içinde yapılır: müşteri iptal ederken çalışan aynı randevuyu tamamlarsa yalnızca biri geçerli olur.
- Randevu kodu `KFR-` ve 6 karakterden oluşur (ör. `KFR-S373JL`); karışabilecek 0/O ve 1/I kullanılmaz.
- İptal: yalnızca kaydın sahibi müşteri, randevu başlamadan yapabilir. Kayıt silinmez, durumu "İptal edildi" olur ve saat yeniden açılır.
- Tamamlama: yalnızca randevunun çalışanı, başlamış aktif randevuyu tamamlayabilir; iptal edilmiş randevu tamamlanamaz.
- Randevu satırları hizmet adı, süre ve ücreti onay anındaki değerle saklar; yönetici sonradan fiyat ya da süre değiştirse de eski kayıt değişmez.

---

## 9. Güvenlik

- Sayfalar rol bazlı `[Authorize(Roles = …)]` ile korunur; menü role göre değişir.
- Servisler rolü ve kaydın sahibini sunucuda yeniden denetler (`ICurrentUser`). Müşteri sorguları `CustomerId`, çalışan sorguları hesaba bağlı `EmployeeId` ile süzülür. Başkasının kaydına erişim denemesi `Forbidden` döner, sayfa HTTP 403 yanıtıyla açılır ve deneme günlüğe yazılır.
- Çıkış işlemi antiforgery belirteci taşıyan POST isteğiyle yapılır. Girişten sonraki dönüş adresi yalnızca uygulama içi olabilir.
- 5 hatalı şifrede 5 dakikalık hesap kilidi; şifre kuralları; benzersiz e-posta. Oturum çerezi dakikada bir veritabanıyla doğrulanır (silinen ya da sıfırlanan hesabın çerezi geçersiz olur).
- Başarısız giriş ya da kayıt denemesinden sonra yazılan şifre sayfaya geri konmaz; diğer alanlar korunur.
- Örnek verilerdeki ad, e-posta ve telefonlar kurgusaldır.

---

## 10. Eksik işlevler ve bilinen sınırlamalar

- E-posta doğrulama, şifre sıfırlama ve hesap ayarları sayfası yok; uygulama e-posta göndermez.
- Yönetici panelinden yeni çalışan veya çalışan hesabı eklenemez; çalışanlar ve hesaplar örnek verilerden gelir. Yönetici hizmet ekler, düzenler, pasife alır; çalışan yetkinliklerini, çalışma saatlerini ve kapalı saatleri yönetir.
- Randevu taşıma/erteleme yok; müşteri iptal edip yeni randevu alır. Çalışan randevu iptal edemez, yalnızca tamamlar.
- Oturumlar arasında anlık bildirim yok: "Randevularım" ve çalışan takvimi 30 saniyede bir yenilenir; ana sayfadaki ve randevu ekranındaki saatler seçim değiştiğinde, randevu ekranındakiler ayrıca başarısız bir onaydan sonra güncellenir. Onay anındaki sunucu denetimi her durumda çalışır.
- Saatler sunucunun yerel saat dilimine göre hesaplanır; salon ile sunucunun aynı saat diliminde olduğu varsayılır.
- SQLite `decimal` değerleri metin olarak sakladığı için ücret toplamı ve ücrete göre sıralama uygulama tarafında yapılır.
- Sitedeki bütün fotoğraflar (çalışan portreleri, salon, hizmetler ve galeri) yapay zekâ (ChatGPT) ile üretildi; fotoğraflardaki kişiler gerçek değildir.
- Yazı tipleri (başlıklarda Young Serif, metinlerde Onest) Google Fonts'tan yüklenir; internet yoksa sayfalar bilgisayardaki yazı tipleriyle açılır.
- Sayfalar önce sunucuda ön çizildiği (prerender) için bir yetkisiz erişim denemesi günlükte iki satır olarak görünür.
- Örnek veriler kurulum tarihine göre yerleşir; uzun süre sonra demo yapılacaksa veritabanını `--reset-db` ile yenileyin.

---

## 11. Anlatım videosu planı (5–15 dakika)

| Süre | Bölüm | Anlatan |
|---|---|---|
| 0:00–1:00 | Ekip, proje ve teknoloji (Blazor Web App, EF Core + SQLite, Identity) | Ömer |
| 1:00–2:30 | `dotnet run --project KuaforRandevu -- --reset-db`; günlükte migration ve örnek veri; `App_Data/kuafor.db`; deneme hesapları | Murat |
| 2:30–4:30 | Ana sayfa ve günün boş saatleri; Senaryo 1: çoklu hizmet, uygun çalışan, toplam süre/ücret; yeniden başlatınca kayıtların korunması | Ömer |
| 4:30–6:30 | Senaryo 2: iki oturumla çakışan onay, iptal sonrası saatin açılması; `BookingService` içindeki işlem ve `ScheduleVersion` | Ömer |
| 6:30–8:00 | Senaryo 3: çalışan takvimi, tamamlama, başka çalışanın kaydında 403 | Kerem |
| 8:00–9:00 | Senaryo 4: başka müşterinin kaydında 403, sunucu günlüğü, kaydın değişmediği | Kerem |
| 9:00–11:00 | Yönetici paneli: fiyat değişikliği, kapalı saat, çalışma saati; ilgili servis ve `docs/veritabani-iliskileri.svg` üzerinden veritabanı ilişkileri | Murat |
| 11:00–12:30 | Kod turu: bileşenler ve form doğrulama, `AvailabilityService`, sahiplik denetimi; `dotnet test` çıktısı | Herkes |
| 12:30–13:30 | Eksik işlevler ve kapanış | Herkes |

---

## 12. Teslim paketi

ZIP içinde kaynak kod, çözüm ve proje dosyaları, migration'lar, örnek veri dosyaları (`Data/Seed/*.json`), ilişki diyagramı, ekran görüntüleri, bu doküman ve kısa özeti `proje.txt` bulunur. Veritabanı ilk çalıştırmada kendiliğinden kurulduğu için `App_Data` eklenmez, paylaşılan kopya `docs/veritabani` içindedir; derleme çıktıları (`bin`, `obj`) ve `.vs` de eklenmez. Depo kök klasöründe şu komut temiz bir paket oluşturur (Windows 10 ve üstündeki `tar` ile):

```powershell
tar -a -c -f KuaforRandevu-teslim.zip --exclude=bin --exclude=obj --exclude=.vs --exclude=App_Data --exclude=TestResults .config .gitignore README.md proje.txt docs KuaforRandevu.sln KuaforRandevu KuaforRandevu.Tests
```
