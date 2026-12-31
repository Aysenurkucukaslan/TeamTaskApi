# KARARLAR.md

Bu dosya, `TeamTaskApi` projesinde verilen en önemli tasarım kararlarını, iş yükü raporu performans analizini ve düşünme sorusunun cevabını içerir. Tüm maddeler doğrudan mevcut kodla uyumludur.

---

## 1. Temel Mimari Kararlar

### Karar 1: Tek API projeli katmanlı yapı ve iş kurallarının `TaskService` içinde toplanması
- **Karar:** Çok projeli Clean Architecture yerine tek API projesi (`Controllers`, `Services`, `Middleware`, `Data`, `Models`, `Dtos`) + tek test projesi kullandım. 5 iş kuralının tamamını `src/TeamTaskApi/Services/TaskService.cs` içine topladım; Controller'lar yalnızca HTTP yönlendirme ve cevap dönme işini yapar.
- **Neden:** Bu projede tek bir domain (görev takibi) ve 3 küçük controller var. İş kurallarının tek merkezde durması hem kodun okunmasını kolaylaştırıyor hem de otomatik testlerde HTTP katmanını ayağa kaldırmadan doğrudan `TaskService` üzerinden tüm kuralları test etmeyi sağlıyor.
- **Alternatif:** Domain/Application/Infrastructure/Api olmak üzere 4 katmanlı Clean Architecture + MediatR/CQRS veya kuralları doğrudan Controller'ların içine yazmak.
- **Bedeli:** Proje gelecekte çok büyüyüp onlarca modüle ayrılırsa tek proje klasörleri kalabalıklaşabilir; ancak bu vaka çalışmasının ölçeğinde gereksiz soyutlama maliyetini ortadan kaldırıyor.

### Karar 2: İlişkisel veritabanı olarak SQLite seçilmesi
- **Karar:** EF Core 8 ile birlikte SQLite (`teamtask.db`) kullandım.
- **Neden:** Doküman temiz bir bilgisayarda yalnızca README adımlarıyla uygulamanın çalışmasını bekliyor. SQLite ile Docker, SQL Server veya PostgreSQL kurulumu olmadan `dotnet run` ile gerçek ilişkisel veritabanı (foreign key, transaction, indeks) anında ayağa kalkıyor. Testlerde de bellek içi gerçek SQLite (`DataSource=:memory:`) kullandığım için üretim sorgusuyla test ortamı birebir aynı çalışıyor.
- **Alternatif:** PostgreSQL veya SQL Server kullanmak.
- **Bedeli:** SQLite aynı anda tek yazıcıya izin verdiğinden yüksek eşzamanlı yazma trafiğinde üretim için ideal değildir. Ayrıca `DateTime` değerlerini metin (`yyyy-MM-dd HH:mm:ss.fffffff`) olarak sakladığı için ham SQL sorgularında tarih formatına dikkat etmek gerekir (`ReportService.cs` içinde bu format açıkça eşleştirilmiştir).

### Karar 3: İsteği yapan kullanıcının `X-User-Id` başlığıyla iletilmesi
- **Karar:** Tüm `/api/*` isteklerinde `X-User-Id` HTTP başlığı zorunlu tutuldu ve `CurrentUserMiddleware` içinde veritabanından doğrulanıp `ICurrentUserAccessor` (Scoped) servisine yazıldı. `/swagger` yolları arayüzün açılabilmesi için bu kontrolden hariç tutuldu.
- **Neden:** Kayıt/giriş ve JWT beklenmediği için en basit, şeffaf ve Swagger/curl/`.http` ile tek hamlede denenebilir çözüm bu oldu. Her controller'da tekrar tekrar header kontrolü yapmak yerine middleware ile tek noktada yönetildi.
- **Alternatif:** Query string (`?userId=1`) veya request body içinde kullanıcı ID'si göndermek.
- **Bedeli:** Gerçek bir kimlik doğrulama değildir; isteyen herkes başlık değerini değiştirerek başka bir kullanıcı gibi istek atabilir. Bu durum yalnızca staj vaka çalışmasının "JWT/giriş beklenmiyor" kısıtı nedeniyle bilinçli bir tercihtir.

### Karar 4: Tamamlama süresinin `TaskStatusHistories` tablosundan ve toplu SQL CTE ile hesaplanması
- **Karar:** `TaskItems` tablosuna ayrıca `StartedAt` / `CompletedAt` kolonları eklemek yerine tek gerçek kaynak (single source of truth) olarak `TaskStatusHistories` tablosunu tuttum. İş yükü raporunu ise `ReportService.cs` içinde veritabanında tek seferde çalışan bir SQL CTE sorgusuyla hesapladım.
- **Neden:** İki farklı yerde aynı zaman bilgisini saklamak tutarsızlık riski doğurur. Ayrıca 10.000 görevi C# belleğine çekip `ToList()` ile döngüye sokmak yerine hesaplamayı doğrudan veritabanına yaptırmak bellek kullanımını düşürür ve sorguyu hızlandırır. `Users` tablosundan `LEFT JOIN` yapıldığı için hiç görevi olmayan kullanıcılar da raporda görünür.
- **Alternatif:** `TaskItems` üzerinde `StartedAt`/`CompletedAt` kolonları tutmak veya tüm verileri EF Core ile belleğe çekip LINQ ile gruplamak.
- **Bedeli:** SQL sorgusu SQLite'a özel `julianday()` fonksiyonunu kullanıyor; ileride PostgreSQL'e geçilirse bu tarih farkı ifadesinin (`EXTRACT(EPOCH FROM ...)`) güncellenmesi gerekir.

### Karar 5: Bilerek yapılmayan şeyler ve belgede belirtilmeyen durumlar için varsayımlar
- **Karar:** Repository / Generic Repository / UnitOfWork / AutoMapper / MediatR eklemedim; doğrudan `AppDbContext` ve elle yazılmış DTO dönüşümleri kullandım. Ek olarak şu edge-case kararlarını verdim:
  - C#'ın `System.Threading.Tasks.Task` sınıfıyla çakışmaması için görev varlığına **`TaskItem`** adını verdim.
  - Yeni görevler her zaman **`ToDo`** durumunda başlar; `CreateTaskRequest` içinde `Status` alanı alınmaz.
  - Aynı durumdan aynı duruma geçiş (`ToDo → ToDo`) reddedilir (`409 Conflict`).
  - `Done` olmuş bir göreve yeni alt görev eklenmesi reddedilir (`409 Conflict`), böylece tamamlanmış görevin tamamlanmamış alt görevi olması engellenir.
  - Bir görev silindiğinde alt görevleri ve durum geçmişi **cascade delete** ile silinir; kullanıcı silme davranışında ise `Restrict` seçildi.
  - Son 30 günde hiç görev tamamlamamış kullanıcının `averageCompletionHours` alanı `0` yerine **`null`** döner (yanıltıcı olmaması için).
  - Tüm tarihler **UTC** olarak saklanır ve karşılaştırılır.
  - `TaskItems` üzerinde `InProgress` olan bir görev aynı kullanıcıya tekrar atanırsa kendi görevi limit hesabına dahil edilmez (`excludeTaskId`).
- **Neden:** EF Core zaten kendi içinde Repository ve UnitOfWork işlevini görür; ekstra katmanlar bu ölçekte kodu gereksiz uzatır. Edge-case kuralları ise iş kurallarının açık kapı bırakmadan tutarlı çalışması için eklendi.
- **Alternatif:** Generic repository katmanı, AutoMapper ve soft delete (`IsDeleted`) eklemek.
- **Bedeli:** Soft delete olmadığı için silinen görevlerin geçmişi de veritabanından kalıcı olarak kalkar.

---

## 2. İş Yükü Raporu: Sorgu, İndeksler ve Ölçülen Süre

### Kullanılan Sorgu Özeti (`ReportService.cs`)
Sorgu 3 CTE'den oluşur ve `Users` tablosuna `LEFT JOIN` ile bağlanır:
1. **`DoneLast30`:** `TaskStatusHistories` tablosunda son 30 günde `ToStatus = 3 (Done)` olan kayıtları bulur ve her görev için `Done` öncesindeki en son `ToStatus = 2 (InProgress)` zamanını (`MAX(p.ChangedAt)`) eşleştirir.
2. **`CompletionStats`:** `TaskItems` ile birleştirip kullanıcı bazında `COUNT(*)` ve `AVG((julianday(DoneAt) - julianday(StartedAt)) * 24.0)` hesaplar.
3. **`TaskCounts`:** `TaskItems` üzerinde tek geçişte açık görevleri (`Status IN (1, 2)`) ve geciken görevleri (`Status <> 3 AND DueDate < @now`) sayar.

### Eklenen İndeksler (`AppDbContext.cs`)
- `IX_TaskItems_AssignedUserId_Status_DueDate` (`TaskItems`): Kullanıcı bazlı açık/geciken görev sayımı, 3 `InProgress` limiti kontrolü ve kullanıcı+durum listeleme filtresi için.
- `IX_TaskItems_Status_DueDate` (`TaskItems`): Yalnızca duruma göre görev listeleme filtresi için.
- `IX_Subtasks_TaskItemId_IsCompleted` (`Subtasks`): Görevi `Done` yaparken tamamlanmamış alt görev kontrolü için.
- `IX_TaskStatusHistories_TaskItemId_ToStatus_ChangedAt` (`TaskStatusHistories`): Bir görevin `InProgress` başlangıç zamanını hızlı bulmak için.
- `IX_TaskStatusHistories_ToStatus_ChangedAt` (`TaskStatusHistories`): Son 30 günde `Done` olan kayıtları hızlı filtrelemek için.

### Ölçülen Performans (10.000 Görev + Durum Geçmişi)
`dotnet run --project src/TeamTaskApi -- --seed-bulk` ile **10.000 görev** ve ilgili durum geçmişi kayıtları **5,18 saniyede** SQLite'a eklendi. Ardından `GET /api/reports/workload` uç noktası art arda 3 kez ölçüldü:

| Çalıştırma | Süre |
|---|---:|
| 1. istek (soğuk / ilk sorgu) | **229 ms** |
| 2. istek | **160 ms** |
| 3. istek (sıcak) | **111 ms** |

*(Ölçüm yerel geliştirme ortamında HTTP isteği + JSON serileştirme dahil toplam uçtan uca süredir.)*

---

## 3. Düşünme Sorusu (Eşzamanlılık / Race Condition)

> **Senaryo:** Mehmet'in `InProgress` durumunda 2 görevi var. Mehmet A görevini, yöneticisi Ayşe de Mehmet'in B görevini **tam aynı anda** başlatıyor.

### 1. Senin kodunda bu durumda ne olur? Neden?
Mevcut `TaskService.ChangeStatusAsync` kodunda bir **"kontrol et, sonra yaz" (check-then-act / TOCTOU)** yarış durumu vardır:
- İki istek de aynı anda çalışmaya başlarsa, ikisi de `EnsureUserUnderInProgressLimitAsync` içindeki `COUNT(*)` sorgusunu henüz karşı taraf `SaveChangesAsync()` yapmadan çalıştırıp Mehmet'in aktif görev sayısını **`2`** olarak okur.
- İki istek de `2 < 3` kontrolünü geçer.
- Ardından ikisi de `SaveChangesAsync()` çağırır. SQLite tek yazıcı kilidiyle iki yazma işlemini sırayla işlese bile artık kontrol aşaması geçildiği için hem A hem B görevi `InProgress` olur ve Mehmet'in **4 aktif görevi** oluşarak Kural 3 bozulur.

### 2. Sınırın aşılmasını nasıl önlersin?
- **SQLite'da:** `ChangeStatusAsync` içindeki durum/limit kontrolü, görev güncellemesi ve tarihçe ekleme adımlarının tamamını **`BEGIN IMMEDIATE`** transaction'ı içine alırım. Bu modda SQLite yazma kilidini transaction başlar başlamaz alır; ikinci istek ilkinin commit'ini bekler, ardından güncel sayıyı (`3`) görür ve `409 Conflict` ile reddedilir. (Eşzamanlılıkta "database is locked" almamak için makul bir `busy_timeout` da ayarlanır.)
- **PostgreSQL / SQL Server gibi üretim veritabanlarında:** Tüm tabloyu kilitlemek yerine **hedef kullanıcı satırını** transaction içinde kilitlerim (ör. PostgreSQL'de `SELECT Id FROM Users WHERE Id = @assignedUserId FOR UPDATE` veya `pg_advisory_xact_lock(@assignedUserId)`). Böylece aynı anda sadece **aynı kullanıcının** `InProgress` geçişleri sıraya girer; farklı kullanıcıların görevleri birbirini bloklamadan eşzamanlı çalışmaya devam eder.
- **Ek not:** `UpdateTaskAsync` içindeki `InProgress` görev atama değişikliği de aynı kilidi kullanmalıdır ki atama değiştirme ile görev başlatma arasında da aynı yarış durumu yaşanmasın.
