using AnteMortemWeb.UI.Dtos;
using AnteMortemWeb.UI.Dtos.AnlikStokDto;
using AnteMortemWeb.UI.Dtos.CustomerDtos;
using AnteMortemWeb.UI.Dtos.ShipmentDto;
using AnteMortemWeb.UI.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Linq;
using System.Text;
using static AnteMortemWeb.UI.Dtos.LableDto.LabelDto;
using static AnteMortemWeb.UI.Dtos.ShipmentDto.ShipmentDto;

namespace AnteMortemWeb.UI.Controllers
{
    public class ShipmentController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly string _apiBaseUrl = "https://localhost:7194/api/Shipments";

        public ShipmentController(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        private List<string> ParseCustomersJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<string>();
            try
            {
                var list = JsonConvert.DeserializeObject<List<string>>(json);
                if (list != null && list.Count > 0) return list;
            }
            catch { }
            try
            {
                var customers = JsonConvert.DeserializeObject<List<ResultCustomerDto>>(json);
                if (customers != null && customers.Count > 0)
                {
                    return customers.Select(x => x.CustomerName).Distinct().ToList();
                }
            }
            catch { }
            try
            {
                var dynamicList = JsonConvert.DeserializeObject<List<dynamic>>(json);
                if (dynamicList != null)
                {
                    var names = new List<string>();
                    foreach (var item in dynamicList)
                    {
                        if (item == null) continue;
                        if (item is string s)
                        {
                            names.Add(s);
                        }
                        else if (item.CustomerName != null)
                        {
                            names.Add(item.CustomerName.ToString());
                        }
                        else if (item.customerName != null)
                        {
                            names.Add(item.customerName.ToString());
                        }
                        else if (item.Name != null)
                        {
                            names.Add(item.Name.ToString());
                        }
                        else if (item.name != null)
                        {
                            names.Add(item.name.ToString());
                        }
                    }
                    return names.Distinct().ToList();
                }
            }
            catch { }
            return new List<string>();
        }

        private List<string> ParseStocksJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<string>();
            try
            {
                var stocks = JsonConvert.DeserializeObject<List<AnlikStokDto.ResultAnlikStokDto>>(json);
                if (stocks != null && stocks.Count > 0)
                {
                    return stocks.Select(x => x.StockName).Distinct().ToList();
                }
            }
            catch { }
            try
            {
                var stocksObj = JsonConvert.DeserializeObject<List<dynamic>>(json);
                if (stocksObj != null)
                {
                    var names = new List<string>();
                    foreach (var item in stocksObj)
                    {
                        if (item == null) continue;
                        if (item is string s)
                        {
                            names.Add(s);
                        }
                        else if (item.StockName != null)
                        {
                            names.Add(item.StockName.ToString());
                        }
                        else if (item.stockName != null)
                        {
                            names.Add(item.stockName.ToString());
                        }
                    }
                    return names.Distinct().ToList();
                }
            }
            catch { }
            return new List<string>();
        }

       
        [HttpGet]
        public async Task<IActionResult> Index(string customer, DateTime? date, int page = 1, int limit = 20)
        {
            var client = _httpClientFactory.CreateClient();

            // 1. MÜŞTERİLERİ ÇEK
            var customersUrl = "https://localhost:7194/api/Customer";
            var customersResponse = await client.GetAsync(customersUrl);

            if (customersResponse.IsSuccessStatusCode)
            {
                var customersJson = await customersResponse.Content.ReadAsStringAsync();
                ViewBag.Customers = ParseCustomersJson(customersJson);
            }
            else
            {
                ViewBag.Customers = new List<string>();
            }

            // 2. QUERY OLUŞTUR
            var url = $"{_apiBaseUrl}?page={page}&limit={limit}";
            var response = await client.GetAsync(url);

            var viewModel = new PaginatedShipmentViewModel
            {
                Shipments = new List<ResultShipmentDto>(),
                TotalCount = 0,
                CurrentPage = page,
                PageSize = limit
            };

            if (response.IsSuccessStatusCode)
            {
                var jsonData = await response.Content.ReadAsStringAsync();

                try
                {
                    var paginated = JsonConvert.DeserializeObject<AnteMortemWeb.UI.Dtos.ShipmentDto.PaginatedShipmentDto>(jsonData);
                    if (paginated != null && paginated.Data != null)
                    {
                        viewModel.Shipments = paginated.Data;
                        viewModel.TotalCount = paginated.Total;
                    }
                }
                catch
                {
                    var values = JsonConvert.DeserializeObject<List<ResultShipmentDto>>(jsonData) ?? new List<ResultShipmentDto>();
                    viewModel.Shipments = values;
                    viewModel.TotalCount = values.Count;
                }
            }

            if (!string.IsNullOrEmpty(customer))
                viewModel.Shipments = viewModel.Shipments.Where(x => x.CustomerName?.Contains(customer, StringComparison.OrdinalIgnoreCase) ?? false).ToList();

            if (date.HasValue)
                viewModel.Shipments = viewModel.Shipments.Where(x => x.Date == date.Value.Date).ToList();

            ViewBag.Customer = customer;
            ViewBag.Date = date?.ToString("yyyy-MM-dd");

            return View(viewModel);
        }

        public async Task<IActionResult> Details(int id)
        {
            var client = _httpClientFactory.CreateClient();
            var response = await client.GetAsync($"{_apiBaseUrl}/{id}");
            if (response.IsSuccessStatusCode)
            {
                var jsonData = await response.Content.ReadAsStringAsync();
                var value = JsonConvert.DeserializeObject<ResultShipmentDto>(jsonData);
                return View(value);
            }
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> CreateShipment()
        {
            var client = _httpClientFactory.CreateClient();

            // CUSTOMER
            var customersUrl = "https://localhost:7194/api/Customer";
            var customersResponse = await client.GetAsync(customersUrl);

            if (customersResponse.IsSuccessStatusCode)
            {
                var customersJson = await customersResponse.Content.ReadAsStringAsync();
                ViewBag.Customers = ParseCustomersJson(customersJson);
            }
            else
            {
                ViewBag.Customers = new List<string>();
            }

            // STOCK (Anlık Stok)
            var stockUrl = "https://localhost:7194/api/AnlikStok";
            var stockResponse = await client.GetAsync(stockUrl);

            if (stockResponse.IsSuccessStatusCode)
            {
                var stockJson = await stockResponse.Content.ReadAsStringAsync();
                var distinctStocks = ParseStocksJson(stockJson);
                ViewBag.AnlikStoks = distinctStocks;
                ViewBag.Stocks = distinctStocks;
                ViewBag.StocksJson = stockJson;
            }
            else
            {
                ViewBag.AnlikStoks = new List<string>();
                ViewBag.Stocks = new List<string>();
            }

            return View(new CreateShipmentDto());
        }

        [HttpPost]
        public async Task<IActionResult> CreateShipment(CreateShipmentDto createShipmentDto)
        {
            var client = _httpClientFactory.CreateClient();

            if (ModelState.IsValid)
            {
                var json = JsonConvert.SerializeObject(createShipmentDto);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.PostAsync(_apiBaseUrl, content);

                if (response.IsSuccessStatusCode)
                {
                    TempData["Success"] = "Kayıt başarıyla eklendi";
                    return RedirectToAction("CreateShipment");
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    ModelState.AddModelError("", "Kayıt Başarısız: " + errorContent);
                }
            }
            else
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                ModelState.AddModelError("", "Form verileri geçersiz: " + string.Join(" | ", errors));
            }

            // HATA DURUMUNDA DROPDOWNLARI TEKRAR YÜKLE
            var customersUrl = "https://localhost:7194/api/Customer";
            var customersResponse = await client.GetAsync(customersUrl);
            if (customersResponse.IsSuccessStatusCode)
            {
                var customersJson = await customersResponse.Content.ReadAsStringAsync();
                ViewBag.Customers = ParseCustomersJson(customersJson);
            }
            else
            {
                ViewBag.Customers = new List<string>();
            }

            var stockUrl = "https://localhost:7194/api/AnlikStok";
            var stockResponse = await client.GetAsync(stockUrl);
            if (stockResponse.IsSuccessStatusCode)
            {
                var stockJson = await stockResponse.Content.ReadAsStringAsync();
                var distinctStocks = ParseStocksJson(stockJson);
                ViewBag.AnlikStoks = distinctStocks;
                ViewBag.Stocks = distinctStocks;
                ViewBag.StocksJson = stockJson;
            }
            else
            {
                ViewBag.AnlikStoks = new List<string>();
                ViewBag.Stocks = new List<string>();
            }

            return View(createShipmentDto);
        }

        [HttpGet]
        public async Task<IActionResult> BulkCreateShipment(string? lotNos)
        {
            var client = _httpClientFactory.CreateClient();

            // CUSTOMER
            var customersResponse = await client.GetAsync("https://localhost:7194/api/Customer");

            if (customersResponse.IsSuccessStatusCode)
            {
                var customersJson = await customersResponse.Content.ReadAsStringAsync();
                ViewBag.Customers = ParseCustomersJson(customersJson);
            }
            else
            {
                ViewBag.Customers = new List<string>();
            }

            // STOCK
            var stockResponse = await client.GetAsync("https://localhost:7194/api/AnlikStok");

            if (stockResponse.IsSuccessStatusCode)
            {
                var stockJson = await stockResponse.Content.ReadAsStringAsync();

                ViewBag.StocksJson = stockJson;

                var distinctStocks = ParseStocksJson(stockJson);

                ViewBag.AnlikStoks = distinctStocks;
                ViewBag.Stocks = distinctStocks;
            }
            else
            {
                ViewBag.AnlikStoks = new List<string>();
                ViewBag.Stocks = new List<string>();
            }

            //----------------------------------------------------------
            // MODEL
            //----------------------------------------------------------

            var model = new CreateBulkShipmentDto
            {
                Date = DateTime.Now,
                Items = new List<ShipmentItemDto>()
            };

            //----------------------------------------------------------
            // LOTLAR GELDİYSE DOLDUR
            //----------------------------------------------------------

            if (!string.IsNullOrWhiteSpace(lotNos))
            {
                var lots = lotNos
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim());

                foreach (var lot in lots)
                {
                    // Using the existing API structure for fetching barcode info
                    var response = await client.GetAsync($"https://localhost:7194/api/Label/barcode/{lot}");

                    if (!response.IsSuccessStatusCode)
                    {
                        Console.WriteLine($"DEBUG: Failed to get barcode info for lot {lot}. Status: {response.StatusCode}");
                        continue;
                    }

                    var json = await response.Content.ReadAsStringAsync();

                    var label = JsonConvert.DeserializeObject<ProductLabelResponseDto>(json);

                    if (label == null)
                        continue;

                    model.Items.Add(new ShipmentItemDto
                    {
                        BatchNo = label.LotNo,

                        ProductName = label.StockName,

                        Quantity = (decimal?)label.Quantity,

                        ExpiryDate = label.ExpiryDate ?? DateTime.Now,

                        TraceabilityBarcode = label.Barcod,

                        MuhafazaDurumu = label.MuhafazaDurumu,

                        PreservationType = label.MuhafazaDurumu,

                        Sorumlu = label.Sorumlu,

                        ProductTemp = label.Sicaklik,

                        VehicleTemp = (label.MuhafazaDurumu?.Trim().ToUpper() == "DONUK") ? -15 : 4,

                        GeneralStatus = "Uygun"
                    });
                }
            }

            return View(model);
        }


        [HttpPost]
        public async Task<IActionResult> BulkCreateShipment(CreateBulkShipmentDto dto)
        {
            var client = _httpClientFactory.CreateClient();

            if (ModelState.IsValid)
            {
                var json = JsonConvert.SerializeObject(dto);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.PostAsync($"{_apiBaseUrl}/bulk", content);

                if (response.IsSuccessStatusCode)
                {
                    TempData["Success"] = "Toplu sevkiyat kaydı başarıyla eklendi";
                    return RedirectToAction("Index");
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    ModelState.AddModelError("", "Kayıt Başarısız: " + errorContent);
                }
            }
            else
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                ModelState.AddModelError("", "Form verileri geçersiz: " + string.Join(" | ", errors));
            }

            // Hata durumunda dropdownları tekrar yükle
            var customersUrl = "https://localhost:7194/api/Customer";
            var customersResponse = await client.GetAsync(customersUrl);
            if (customersResponse.IsSuccessStatusCode)
            {
                var customersJson = await customersResponse.Content.ReadAsStringAsync();
                ViewBag.Customers = ParseCustomersJson(customersJson);
            }
            else
            {
                ViewBag.Customers = new List<string>();
            }

            var stockUrl = "https://localhost:7194/api/AnlikStok";
            var stockResponse = await client.GetAsync(stockUrl);
            if (stockResponse.IsSuccessStatusCode)
            {
                var stockJson = await stockResponse.Content.ReadAsStringAsync();
                var distinctStocks = ParseStocksJson(stockJson);
                ViewBag.AnlikStoks = distinctStocks;
                ViewBag.Stocks = distinctStocks;
                ViewBag.StocksJson = stockJson;
            }
            else
            {
                ViewBag.AnlikStoks = new List<string>();
                ViewBag.Stocks = new List<string>();
            }

            return View(dto);
        }

        public async Task<IActionResult> DeleteShipment(int id)
        {
            var client = _httpClientFactory.CreateClient();
            var response = await client.DeleteAsync($"{_apiBaseUrl}/{id}");
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> UpdateShipment(int id)
        {
            var client = _httpClientFactory.CreateClient();

            var response = await client.GetAsync($"{_apiBaseUrl}/{id}");
            if (!response.IsSuccessStatusCode)
                return RedirectToAction("Index");

            var jsonData = await response.Content.ReadAsStringAsync();
            var value = JsonConvert.DeserializeObject<UpdateShipmentDto>(jsonData);

            // Customer listesi
            var customersUrl = "https://localhost:7194/api/Customer";
            var customersResponse = await client.GetAsync(customersUrl);
            if (customersResponse.IsSuccessStatusCode)
            {
                var customersJson = await customersResponse.Content.ReadAsStringAsync();
                ViewBag.Customers = ParseCustomersJson(customersJson);
            }
            else
            {
                ViewBag.Customers = new List<string>();
            }

            // Stock listesi
            var stockUrl = "https://localhost:7194/api/AnlikStok";
            var stockResponse = await client.GetAsync(stockUrl);
            if (stockResponse.IsSuccessStatusCode)
            {
                var stockJson = await stockResponse.Content.ReadAsStringAsync();
                var distinctStocks = ParseStocksJson(stockJson);
                ViewBag.AnlikStoks = distinctStocks;
                ViewBag.Stocks = distinctStocks;
                ViewBag.StocksJson = stockJson;
            }
            else
            {
                ViewBag.AnlikStoks = new List<string>();
                ViewBag.Stocks = new List<string>();
            }

            return View(value);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateShipment(UpdateShipmentDto dto)
        {
            var client = _httpClientFactory.CreateClient();

            var json = JsonConvert.SerializeObject(dto);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await client.PutAsync($"{_apiBaseUrl}/{dto.Id}", content);

            if (response.IsSuccessStatusCode)
            {
                return RedirectToAction("Index");
            }

            // Hata durumunda tekrar yükle
            var customersUrl = "https://localhost:7194/api/Customer";
            var customersResponse = await client.GetAsync(customersUrl);
            if (customersResponse.IsSuccessStatusCode)
            {
                var customersJson = await customersResponse.Content.ReadAsStringAsync();
                ViewBag.Customers = ParseCustomersJson(customersJson);
            }
            else
            {
                ViewBag.Customers = new List<string>();
            }

            var stockUrl = "https://localhost:7194/api/AnlikStok";
            var stockResponse = await client.GetAsync(stockUrl);
            if (stockResponse.IsSuccessStatusCode)
            {
                var stockJson = await stockResponse.Content.ReadAsStringAsync();
                var distinctStocks = ParseStocksJson(stockJson);
                ViewBag.AnlikStoks = distinctStocks;
                ViewBag.Stocks = distinctStocks;
                ViewBag.StocksJson = stockJson;
            }
            else
            {
                ViewBag.AnlikStoks = new List<string>();
                ViewBag.Stocks = new List<string>();
            }

            return View(dto);
        }

        public async Task<IActionResult> Dashboard()
        {
            var client = _httpClientFactory.CreateClient();
            var response = await client.GetAsync(_apiBaseUrl);
            if (response.IsSuccessStatusCode)
            {
                var jsonData = await response.Content.ReadAsStringAsync();
                var values = JsonConvert.DeserializeObject<List<ResultShipmentDto>>(jsonData);
                return View(values);
            }
            return View(new List<ResultShipmentDto>());
        }
    }
}
























