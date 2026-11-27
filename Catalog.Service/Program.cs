using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace Catalog.Service
{
    public class ProductDto
    {
        public string Sku { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public int Stock { get; set; }
        public decimal Price { get; set; }
    }

    internal class Program
    {
        private static readonly List<ProductDto> _inventory = new List<ProductDto>
        {
            new ProductDto { Sku = "ELK-01", Name = "Kablosuz ANC Kulaklık", Category = "Ses & Müzik", Stock = 10, Price = 2500m },
            new ProductDto { Sku = "ELK-02", Name = "Mekanik RGB Klavye", Category = "Bilgisayar", Stock = 25, Price = 1850m },
            new ProductDto { Sku = "ELK-03", Name = "27 inç 165Hz IPS Monitör", Category = "Ekran", Stock = 6, Price = 6400m },
            new ProductDto { Sku = "AKS-04", Name = "Ergonomik Kablosuz Mouse", Category = "Aksesuar", Stock = 18, Price = 950m }
        };

        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            var listener = new HttpListener();
            listener.Prefixes.Add("http://localhost:5001/api/catalog/");
            listener.Start();

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("[CATALOG MICROSERVICE] http://localhost:5001/api/catalog/ adresinde çalışıyor...");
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

            // Frontend'den doğrudan istek atılabilmesi için CORS izinleri
            res.AddHeader("Access-Control-Allow-Origin", "*");
            res.AddHeader("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
            res.AddHeader("Access-Control-Allow-Headers", "Content-Type");

            if (req.HttpMethod == "OPTIONS")
            {
                res.StatusCode = 204;
                res.OutputStream.Close();
                return;
            }

            res.ContentType = "application/json; charset=utf-8";

            try
            {
                if (req.HttpMethod == "GET" && req.Url.AbsolutePath.EndsWith("/products"))
                {
                    await WriteResponseAsync(res, 200, SerializeProducts(_inventory));
                }
                else if (req.HttpMethod == "POST" && req.Url.AbsolutePath.EndsWith("/reserve"))
                {
                    string sku = req.QueryString["sku"];
                    int.TryParse(req.QueryString["qty"], out int qty);

                    var product = _inventory.FirstOrDefault(p => p.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase));
                    if (product == null)
                    {
                        await WriteResponseAsync(res, 404, "{\"error\":\"Ürün bulunamadı\"}");
                        return;
                    }

                    if (qty <= 0 || product.Stock < qty)
                    {
                        await WriteResponseAsync(res, 400, "{\"error\":\"Yetersiz stok veya geçersiz adet\"}");
                        Console.WriteLine($"[POST] /reserve ({sku}) -> 400 Reddedildi");
                        return;
                    }

                    product.Stock -= qty;
                    string payload = $"{{\"sku\":\"{product.Sku}\",\"name\":\"{product.Name}\",\"remainingStock\":{product.Stock},\"unitPrice\":{product.Price.ToString(CultureInfo.InvariantCulture)}}}";
                    await WriteResponseAsync(res, 200, payload);
                    Console.WriteLine($"[POST] /reserve ({sku}, -{qty}) -> 200 OK | Kalan: {product.Stock}");
                }
                else
                {
                    await WriteResponseAsync(res, 404, "{\"error\":\"Endpoint bulunamadı\"}");
                }
            }
            catch (Exception ex)
            {
                await WriteResponseAsync(res, 500, $"{{\"error\":\"{ex.Message}\"}}");
            }
        }

        private static string SerializeProducts(List<ProductDto> list)
        {
            var items = list.Select(p =>
                $"{{\"sku\":\"{p.Sku}\",\"name\":\"{p.Name.Replace("\"", "\\\"")}\",\"category\":\"{p.Category}\",\"stock\":{p.Stock},\"price\":{p.Price.ToString(CultureInfo.InvariantCulture)}}}");
            return "[" + string.Join(",", items) + "]";
        }

        private static async Task WriteResponseAsync(HttpListenerResponse res, int statusCode, string json)
        {
            res.StatusCode = statusCode;
            byte[] buffer = Encoding.UTF8.GetBytes(json);
            res.ContentLength64 = buffer.Length;
            await res.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            res.OutputStream.Close();
        }
    }
}