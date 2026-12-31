# TeamTaskApi – Ekip Görev Takip API'si

Intellium **Backend Geliştirici Stajyeri** vaka çalışması kapsamında geliştirilmiş REST API projesidir.  
Küçük bir yazılım ekibinin görevlerini, alt görevlerini, iş kurallarını, durum geçmişini ve kullanıcı bazlı iş yükü raporlarını yönetir.

> **Not:** C# ve .NET ile ilk projemdir; bu nedenle gereksiz soyutlamalardan kaçınan, okunması kolay ve tek sorumluluklu sade bir yapı tercih edilmiştir. Tasarım kararlarının tamamı [KARARLAR.md](./KARARLAR.md) dosyasında belgelenmiştir.

## Özellikler

- Uygulama ilk açıldığında hazır gelen 4 kullanıcı (Ayşe – Yönetici, Mehmet, Zeynep, Can – Üye)
- Tüm `/api/*` isteklerinde `X-User-Id` başlığı ile kullanıcı doğrulama (eksik veya geçersizse `401`)
- Görev oluşturma, listeleme (sayfalı + durum ve atanan kişi filtreli), detay görüntüleme, güncelleme ve silme
- Alt görev ekleme ve tamamlama
- 5 iş kuralının tamamının uygulanması:
  1. Tek yönlü ve sıralı durum geçişi (`ToDo → InProgress → Done`)
  2. Tamamlanmamış alt görevi olan görevin `Done` yapılamaması
  3. Yönetici dahil her kullanıcı için aynı anda en fazla **3 `InProgress`** görev sınırı (atama değişikliği dahil)
  4. Durumu yalnızca atanan kişinin veya bir yöneticinin değiştirebilmesi
  5. Her durum değişikliğinin tarihçeye kaydedilmesi ve görüntülenebilmesi
- Reddedilen tüm isteklerde uygun HTTP durum kodu ve tutarlı JSON hata cevabı
- 10.000+ görevde hızlı çalışan kullanıcı bazlı iş yükü raporu ve toplu örnek veri komutu
- Tüm iş kuralları ve iş yükü raporu için **xUnit** otomatik testleri
- Swagger UI ve hazır `api.http` dosyası

## Gereksinimler

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (projenin hedef çatısı `net8.0`)
- Harici bir veritabanı kurulumu gerekmez (SQLite kullanılır; uygulama açılışında migration'lar ve 4 kullanıcı otomatik oluşturulur).

## Kurulum ve Çalıştırma

Depoyu klonladıktan sonra proje kök dizininde aşağıdaki komutları çalıştırın:

```bash
# Bağımlılıkları yükle
dotnet restore

# API'yi başlat (http://localhost:5150)
dotnet run --project src/TeamTaskApi
```

API başladığında Swagger arayüzüne şu adresten ulaşabilirsiniz:

```text
http://localhost:5150/swagger
```

## Farklı Kullanıcılarla İstek Atma

Kayıt/giriş veya JWT yerine her `/api/*` isteğinde **`X-User-Id`** HTTP başlığı (header) gönderilir:

| ID | Kullanıcı Adı | Rol |
|---:|---|---|
| `1` | Ayşe | Manager (Yönetici) |
| `2` | Mehmet | Member (Üye) |
| `3` | Zeynep | Member (Üye) |
| `4` | Can | Member (Üye) |

- **Swagger üzerinden:** Sağ üstteki **Authorize** butonuna tıklayın ve `X-User-Id` alanına `1`, `2`, `3` veya `4` yazıp onaylayın.
- **Hazır `.http` dosyası ile:** `src/TeamTaskApi/Requests/api.http` dosyasını Visual Studio, Rider veya VS Code (REST Client eklentisi) ile açıp istekleri doğrudan çalıştırabilirsiniz.
- **`curl` örneği:**

```bash
curl -H "X-User-Id: 1" http://localhost:5150/api/users
```

`X-User-Id` gönderilmezse veya veritabanında olmayan bir ID gönderilirse API `401 Unauthorized` döner.

## Testleri Çalıştırma

```bash
dotnet test
```

## 10.000 Örnek Görev Üretme (Rapor Performans Testi)

İş yükü raporunu 10.000 görevle test etmek için aşağıdaki komutu çalıştırabilirsiniz (bu veri üretimi dokümanda belirtildiği gibi 3 aktif görev sınırına uymaz):

```bash
dotnet run --project src/TeamTaskApi -- --seed-bulk
```

İsterseniz farklı bir kayıt sayısı da verebilirsiniz:

```bash
dotnet run --project src/TeamTaskApi -- --seed-bulk=5000
```

Ardından `GET /api/reports/workload` uç noktasını çağırarak raporu görebilirsiniz.

> **Temiz başlangıca dönmek için:** `src/TeamTaskApi/teamtask.db` dosyasını silip `dotnet run --project src/TeamTaskApi` çalıştırmanız yeterlidir.

## API Uç Noktaları

| Method | Endpoint | Açıklama |
|---|---|---|
| `GET` | `/api/users` | Tüm kullanıcıları listeler |
| `GET` | `/api/tasks?status=&assignedUserId=&page=1&pageSize=20` | Sayfalı ve filtreli görev listesi |
| `GET` | `/api/tasks/{id}` | Görev detayı ve alt görevleri |
| `POST` | `/api/tasks` | Yeni görev oluşturur (her zaman `ToDo` başlar) |
| `PUT` | `/api/tasks/{id}` | Görev bilgilerini günceller (atama değişiminde Kural 3 kontrol edilir) |
| `DELETE` | `/api/tasks/{id}` | Görevi (alt görevleri ve geçmişiyle birlikte) siler |
| `PATCH` | `/api/tasks/{id}/status` | Görev durumunu ilerletir (Kural 1–5) |
| `GET` | `/api/tasks/{id}/history` | Görevin durum değişiklik geçmişi |
| `POST` | `/api/tasks/{id}/subtasks` | Göreve alt görev ekler |
| `PATCH` | `/api/tasks/{id}/subtasks/{subtaskId}/complete` | Alt görevi tamamlandı olarak işaretler |
| `GET` | `/api/reports/workload` | Kullanıcı bazlı iş yükü raporu |

## Tutarlı Hata Cevabı Formatı

Reddedilen tüm istekler (iş kuralı ihlali, yetkisiz erişim, validasyon hatası vb.) aynı JSON yapısıyla döner:

```json
{
  "code": "wip_limit_exceeded",
  "message": "Mehmet adlı kullanıcının zaten 3 adet 'In Progress' görevi var. Maksimum sınır 3 adettir.",
  "status": 409,
  "timestamp": "2026-12-31T14:00:00Z"
}
```

| HTTP Kodu | Kullanım |
|---|---|
| `400 Bad Request` | Geçersiz giriş / doğrulama hatası / atanacak kullanıcı bulunamadı |
| `401 Unauthorized` | `X-User-Id` eksik, sayısal değil veya kullanıcı bulunamadı |
| `403 Forbidden` | Başkasının görevinin durumunu değiştirmeye çalışan üye (Kural 4) |
| `404 Not Found` | URL'deki görev veya alt görev bulunamadı |
| `409 Conflict` | Durum geçişi ihlali, tamamlanmamış alt görev, 3 aktif görev sınırı, `Done` göreve alt görev ekleme |

## Proje Yapısı

```text
TeamTaskApi/
├── TeamTaskApi.sln
├── README.md
├── KARARLAR.md
├── src/
│   └── TeamTaskApi/
│       ├── Controllers/     # İnce HTTP katmanı
│       ├── Services/        # İş kuralları (TaskService) ve rapor sorgusu (ReportService)
│       ├── Middleware/      # X-User-Id doğrulama ve merkezi hata yönetimi
│       ├── Models/          # Veritabanı varlıkları ve enum'lar
│       ├── Dtos/            # İstek/yanıt modelleri
│       ├── Data/            # AppDbContext, Migrations ve SeedData
│       ├── Exceptions/      # ApiException
│       └── Requests/        # api.http test istekleri
└── tests/
    └── TeamTaskApi.Tests/   # xUnit iş kuralı ve rapor testleri
```
