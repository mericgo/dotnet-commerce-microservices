# CommerceMicroservices — .NET / C# Distributed Order & Inventory Engine

İki bağımsız servis (`Catalog.Service` ve `Order.Service`) ile gömülü bir **API Gateway / BFF (Backend-for-Frontend)** arayüzünden oluşan, sıfır harici bağımlılıklı (Zero-Dependency) C# mikroservis mimarisi.

## Mimari Genel Bakış

Sistem, istemci tarafının iç mikroservislerle doğrudan iletişim kurması yerine tek bir giriş noktası (`Order.Service :5002`) üzerinden yönlendirildiği **API Gateway / Reverse Proxy** desenini uygular:

```text
[Web Dashboard / Client]
          │
          ├── GET /                        ──► Embedded Storefront UI (HTML/CSS/JS)
          ├── GET /api/catalog/products    ──► [Order.Service :5002 (Proxy)] ──► GET :5001/api/catalog/products
          └── POST /api/orders/create      ──► [Order.Service :5002]
                                                        │
                                                        ▼ (Sync HTTP/REST)
                                               POST :5001/api/catalog/reserve
                                                        │
                                                        ▼
                                               [Catalog.Service :5001]
```

## Öne Çıkan Teknik Özellikler

* **Servisler Arası Senkron İletişim:** `Order.Service`, gelen sipariş taleplerini doğrulamak ve stok rezervasyonu yapmak için `HttpClient` üzerinden `Catalog.Service` uç noktalarıyla haberleşir.

* **API Gateway & CORS Yönetimi:** Tarayıcı tabanlı istemcilerin çoklu port kısıtlamalarına takılmaması için katalog okuma istekleri `5002` portu üzerinden proxy edilir.

* **Eşzamanlı İstek İşleme (Concurrency):** Her iki servis de `HttpListener` ve `Task.Run` tabanlı çok iş parçacıklı (multi-threaded) asenkron istek döngüsü kullanır.

* **Canlı İstek İzi (Live Trace Log):** Web arayüzü üzerinden tetiklenen her sipariş akışı (`Frontend -> Order Service -> Catalog Service`), zaman damgalı olarak canlı izleme paneline yansıtılır.

## Servisler ve API Uç Noktaları

### 1. Catalog.Service (`http://localhost:5001`)

Ürün kataloğu ve atomik stok düşüm işlemlerinden sorumludur.

* `GET /api/catalog/products` — Mevcut ürün listesini, fiyatlarını ve anlık stok durumlarını JSON olarak döndürür.

* `POST /api/catalog/reserve?sku={sku}&qty={qty}` — İlgili ürün için stok yeterliliğini kontrol eder; uygunsa stoğu düşer (`200 OK`), yetersizse reddeder (`400 Bad Request`).

### 2. Order.Service (`http://localhost:5002`)

Sipariş yaşam döngüsünü yönetir, katalog servisi için proxy görevi görür ve yönetim arayüzünü sunar.

* `GET /` — Canlı Mikroservis Kontrol Panelini (Dashboard) sunar.

* `POST /api/orders/create?sku={sku}&qty={qty}` — Katalog servisinden rezervasyon onayı aldıktan sonra benzersiz bir sipariş numarası (`ORD-XXXXXXXX`) üretir (`201 Created`).

* `GET /api/orders/list` — Onaylanan sipariş geçmişini kronolojik olarak döndürür.

## Kurulum ve Çalıştırma

1. Depoyu klonlayın:

   ```bash
   git clone https://github.com/mericgo/dotnet-commerce-microservices.git
   ```

2. `CommerceMicroservices.sln` dosyasını **Visual Studio** ile açın.

3. Çözüm özelliklerinden **Multiple Startup Projects (Birden Çok Başlangıç Projesi)** seçeneğini aktif edip hem `Catalog.Service` hem de `Order.Service` projelerini **Start** konumuna getirin.

4. Uygulamayı başlatın (`F5`) ve tarayıcıdan **`http://localhost:5002/`** adresine gidin.

---

**Geliştirici:** **Ahmet Meriç Yıldırım** ([@mericgo](https://github.com/mericgo)) tarafından geliştirilmiştir.
