using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace Order.Service
{
    internal class Program
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private static readonly List<string> _orders = new List<string>();

        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            var listener = new HttpListener();
            listener.Prefixes.Add("http://localhost:5002/");
            listener.Start();

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("[ORDER MICROSERVICE & API GATEWAY] http://localhost:5002/ adresinde çalışıyor...");
            Console.ResetColor();

            while (true)
            {
                var context = await listener.GetContextAsync();
                _ = Task.Run(() => HandleRequestAsync(context));
            }
        }

        private static async Task HandleRequestAsync(HttpListenerContext context)
        {
            var req = context.Request;
            var res = context.Response;

            res.AddHeader("Access-Control-Allow-Origin", "*");
            res.AddHeader("Access-Control-Allow-Methods", "GET, POST, OPTIONS");

            if (req.HttpMethod == "OPTIONS")
            {
                res.StatusCode = 204;
                res.OutputStream.Close();
                return;
            }

            try
            {
                // 1. FRONTEND DASHBOARD (GET /)
                if (req.HttpMethod == "GET" && (req.Url.AbsolutePath == "/" || req.Url.AbsolutePath == "/index.html"))
                {
                    res.ContentType = "text/html; charset=utf-8";
                    await WriteResponseAsync(res, 200, GetDashboardHtml());
                    return;
                }

                res.ContentType = "application/json; charset=utf-8";

                // 2. API GATEWAY PROXY (GET /api/catalog/products -> Catalog Service :5001)
                if (req.HttpMethod == "GET" && req.Url.AbsolutePath.EndsWith("/api/catalog/products"))
                {
                    var catalogJson = await _httpClient.GetStringAsync("http://localhost:5001/api/catalog/products");
                    await WriteResponseAsync(res, 200, catalogJson);
                    return;
                }

                // 3. SİPARİŞ OLUŞTURMA ENDPOINT (POST /api/orders/create)
                if (req.HttpMethod == "POST" && req.Url.AbsolutePath.EndsWith("/api/orders/create"))
                {
                    string sku = req.QueryString["sku"];
                    string qty = req.QueryString["qty"];

                    Console.WriteLine($"[INCOMING] Sipariş isteği -> SKU: {sku}, Adet: {qty}");

                    string catalogUrl = $"http://localhost:5001/api/catalog/reserve?sku={sku}&qty={qty}";
                    var catalogResponse = await _httpClient.PostAsync(catalogUrl, null);
                    string catalogBody = await catalogResponse.Content.ReadAsStringAsync();

                    if (!catalogResponse.IsSuccessStatusCode)
                    {
                        Console.WriteLine($"[REJECTED] Catalog reddetti: {catalogBody}");
                        await WriteResponseAsync(res, 400, $"{{\"status\":\"Rejected\",\"reason\":{catalogBody}}}");
                        return;
                    }

                    string orderId = "ORD-" + Guid.NewGuid().ToString().Substring(0, 8).ToUpper();
                    string timestamp = DateTime.Now.ToString("HH:mm:ss");
                    string orderRecord = $"{{\"orderId\":\"{orderId}\",\"timestamp\":\"{timestamp}\",\"qty\":{qty},\"status\":\"Confirmed\",\"catalogResponse\":{catalogBody}}}";
                    _orders.Insert(0, orderRecord);

                    Console.WriteLine($"[CONFIRMED] Sipariş onaylandı: {orderId}");
                    await WriteResponseAsync(res, 201, orderRecord);
                }
                // 4. SİPARİŞ GEÇMİŞİ ENDPOINT (GET /api/orders/list)
                else if (req.HttpMethod == "GET" && req.Url.AbsolutePath.EndsWith("/api/orders/list"))
                {
                    string json = "[" + string.Join(",", _orders) + "]";
                    await WriteResponseAsync(res, 200, json);
                }
                else
                {
                    await WriteResponseAsync(res, 404, "{\"error\":\"Endpoint bulunamadı\"}");
                }
            }
            catch (Exception ex)
            {
                res.ContentType = "application/json; charset=utf-8";
                await WriteResponseAsync(res, 500, $"{{\"error\":\"Servis iletişim hatası: {ex.Message}\"}}");
            }
        }

        private static async Task WriteResponseAsync(HttpListenerResponse res, int statusCode, string content)
        {
            res.StatusCode = statusCode;
            byte[] buffer = Encoding.UTF8.GetBytes(content);
            res.ContentLength64 = buffer.Length;
            await res.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            res.OutputStream.Close();
        }

        private static string GetDashboardHtml()
        {
            return @"<!DOCTYPE html>
<html lang='tr'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>CommerceMicroservices | Live Dashboard</title>
    <style>
        * { box-sizing: border-box; margin: 0; padding: 0; font-family: 'Segoe UI', system-ui, sans-serif; }
        body { background: #0f172a; color: #f8fafc; padding: 24px; }
        .container { max-width: 1150px; margin: 0 auto; }
        header { display: flex; justify-content: space-between; align-items: center; border-bottom: 1px solid #1e293b; padding-bottom: 16px; margin-bottom: 24px; }
        h1 { font-size: 1.5rem; color: #38bdf8; }
        .badges { display: flex; gap: 10px; }
        .badge { padding: 6px 12px; border-radius: 999px; font-size: 0.8rem; font-weight: 600; background: #1e293b; border: 1px solid #334155; }
        .badge.catalog { color: #22d3ee; border-color: #0891b2; }
        .badge.order { color: #4ade80; border-color: #16a34a; }
        .grid { display: grid; grid-template-columns: 1.3fr 1fr; gap: 24px; }
        .card { background: #1e293b; border-radius: 12px; padding: 20px; border: 1px solid #334155; }
        .card h2 { font-size: 1.1rem; margin-bottom: 16px; color: #e2e8f0; display: flex; justify-content: space-between; }
        .product-item { background: #0f172a; border: 1px solid #334155; border-radius: 8px; padding: 14px; margin-bottom: 12px; display: flex; justify-content: space-between; align-items: center; }
        .p-info h3 { font-size: 1rem; color: #f1f5f9; }
        .p-meta { font-size: 0.82rem; color: #94a3b8; margin-top: 4px; }
        .stock-pill { display: inline-block; padding: 2px 8px; border-radius: 4px; font-weight: 600; background: #1e293b; color: #38bdf8; }
        .stock-pill.low { background: #450a0a; color: #fca5a5; }
        .actions { display: flex; gap: 8px; align-items: center; }
        input[type='number'] { width: 56px; padding: 6px; border-radius: 6px; border: 1px solid #475569; background: #1e293b; color: white; text-align: center; }
        button { background: #2563eb; color: white; border: none; padding: 8px 14px; border-radius: 6px; cursor: pointer; font-weight: 600; transition: 0.15s; }
        button:hover { background: #1d4ed8; }
        button:disabled { background: #475569; cursor: not-allowed; }
        .order-item { background: #0f172a; border-left: 4px solid #22c55e; padding: 12px; border-radius: 6px; margin-bottom: 10px; font-size: 0.88rem; }
        .order-top { display: flex; justify-content: space-between; font-weight: 700; color: #4ade80; margin-bottom: 4px; }
        .log-box { margin-top: 20px; background: #020617; border: 1px solid #1e293b; border-radius: 8px; padding: 12px; font-family: Consolas, monospace; font-size: 0.82rem; color: #94a3b8; max-height: 150px; overflow-y: auto; }
        .log-box div { margin-bottom: 4px; }
        @media (max-width: 800px) { .grid { grid-template-columns: 1fr; } }
    </style>
</head>
<body>
<div class='container'>
    <header>
        <div>
            <h1>CommerceMicroservices Dashboard</h1>
            <p style='color:#94a3b8; font-size:0.85rem; margin-top:4px;'>C# .NET REST Mikroservisler Arası Senkron İletişim Paneli</p>
        </div>
        <div class='badges'>
            <span class='badge catalog'>● Catalog Service :5001</span>
            <span class='badge order'>● Order Service :5002</span>
        </div>
    </header>

    <div class='grid'>
        <div class='card'>
            <h2>Ürün Kataloğu <span style='font-size:0.8rem; color:#22d3ee;'>PROXY :5002 -> :5001/api/catalog/products</span></h2>
            <div id='product-list'>Yükleniyor...</div>
        </div>

        <div class='card'>
            <h2>Onaylanan Siparişler <span style='font-size:0.8rem; color:#4ade80;'>POST :5002/api/orders/create</span></h2>
            <div id='order-list'><p style='color:#64748b; font-size:0.9rem;'>Henüz sipariş oluşturulmadı.</p></div>
        </div>
    </div>

    <div class='log-box' id='trace-log'>
        <div>[SYSTEM] Dashboard hazır. Bir ürün için 'Sipariş Ver' butonuna tıklayarak servisler arası REST akışını başlatın.</div>
    </div>
</div>

<script>
    const CATALOG_API = 'http://localhost:5002/api/catalog';
    const ORDER_API = 'http://localhost:5002/api/orders';

    function addLog(msg, color = '#94a3b8') {
        const box = document.getElementById('trace-log');
        const line = document.createElement('div');
        line.style.color = color;
        line.textContent = `[${new Date().toLocaleTimeString()}] ${msg}`;
        box.prepend(line);
    }

    async function loadProducts() {
        try {
            const res = await fetch(`${CATALOG_API}/products`);
            if (!res.ok) throw new Error('HTTP ' + res.status);
            const products = await res.json();
            const container = document.getElementById('product-list');
            container.innerHTML = products.map(p => `
                <div class='product-item'>
                    <div class='p-info'>
                        <h3>${p.name} <span style='color:#64748b; font-size:0.8rem;'>(${p.sku})</span></h3>
                        <div class='p-meta'>
                            Kategori: ${p.category} | Fiyat: <strong>${p.price.toLocaleString('tr-TR')} ₺</strong> | 
                            Stok: <span class='stock-pill ${p.stock <= 3 ? 'low' : ''}'>${p.stock} adet</span>
                        </div>
                    </div>
                    <div class='actions'>
                        <input type='number' id='qty-${p.sku}' value='1' min='1' max='${p.stock}' ${p.stock === 0 ? 'disabled' : ''}>
                        <button onclick=""placeOrder('${p.sku}')"" ${p.stock === 0 ? 'disabled' : ''}>
                            ${p.stock === 0 ? 'Tükendi' : 'Sipariş Ver'}
                        </button>
                    </div>
                </div>
            `).join('');
        } catch (err) {
            document.getElementById('product-list').innerHTML = '<p style=""color:#f87171;"">Catalog Service (:5001) bağlantısı kurulamadı. İki servisin de çalıştığından emin olun.</p>';
        }
    }

    async function loadOrders() {
        const res = await fetch(`${ORDER_API}/list`);
        const orders = await res.json();
        const container = document.getElementById('order-list');
        if (orders.length === 0) return;

        container.innerHTML = orders.map(o => `
            <div class='order-item'>
                <div class='order-top'>
                    <span>${o.orderId}</span>
                    <span>${o.timestamp}</span>
                </div>
                <div>Ürün: <strong>${o.catalogResponse.name}</strong> (${o.qty} adet)</div>
                <div style='color:#94a3b8; font-size:0.8rem; margin-top:2px;'>
                    Tutar: ${(o.catalogResponse.unitPrice * o.qty).toLocaleString('tr-TR')} ₺ | Kalan Stok: ${o.catalogResponse.remainingStock}
                </div>
            </div>
        `).join('');
    }

    async function placeOrder(sku) {
        const qty = document.getElementById(`qty-${sku}`).value;
        addLog(`Frontend -> POST :5002/api/orders/create?sku=${sku}&qty=${qty}`, '#38bdf8');
        addLog(`Order Service (:5002) -> POST :5001/api/catalog/reserve?sku=${sku}&qty=${qty} çağrısı yapılıyor...`, '#eab308');

        const res = await fetch(`${ORDER_API}/create?sku=${sku}&qty=${qty}`, { method: 'POST' });
        const data = await res.json();

        if (!res.ok) {
            addLog(`[HATA] Sipariş reddedildi: ${data.reason?.error || 'Bilinmeyen hata'}`, '#f87171');
            alert('Sipariş oluşturulamadı: ' + (data.reason?.error || 'Stok yetersiz'));
            return;
        }

        addLog(`[BAŞARILI] ${data.orderId} onaylandı! Catalog stok güncellendi (Kalan: ${data.catalogResponse.remainingStock}).`, '#4ade80');
        await loadProducts();
        await loadOrders();
    }

    loadProducts();
    loadOrders();
</script>
</body>
</html>";
        }
    }
}