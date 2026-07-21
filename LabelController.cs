using AnteMortemAPİ.Context;
using AnteMortemAPİ.Entitity;
using AnteMortemAPİ.Migrations;
using AnteMortemWeb.UI.Context;
using AnteMortemWeb.UI.Dtos.DepoDto;
using AnteMortemWeb.UI.Dtos.LableDto;
using AnteMortemWeb.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static AnteMortemWeb.UI.Dtos.LableDto.LabelDto;

namespace AnteMortemWeb.UI.Controllers
{
    public class LabelController : Controller
    {
        private readonly Apicontext _context;
        private readonly IArgoxPrintService _printService;

        public LabelController(Apicontext context, IArgoxPrintService printService)
        {
            _context = context;
            _printService = printService;
        }

        [HttpGet("GetLabelByLotNo")]
        public async Task<IActionResult> GetLabelByLotNo(string lotNo)
        {
            if (string.IsNullOrWhiteSpace(lotNo)) return BadRequest("LotNo boş");
            lotNo = lotNo.Trim();

            var label = await _context.ProductLabels
                .FirstOrDefaultAsync(x => x.LotNo == lotNo);

            if (label == null)
            {
                var receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.LotNo == lotNo);
                if (receipt != null)
                {
                    return Ok(new LabelDto.ProductLabelResponseDto
                    {
                        LotNo = receipt.LotNo,
                        StockName = receipt.StockName,
                        Quantity = receipt.Quantity,
                        CompanyName = receipt.CompanyName,
                        ExpiryDate = receipt.ExpiryDate,
                        DepoId = 1,
                        AktifMi = true
                    });
                }

                var kesim = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == lotNo || x.ParentBatchNo == lotNo);
                if (kesim != null)
                {
                    return Ok(new LabelDto.ProductLabelResponseDto
                    {
                        LotNo = kesim.KupeNo,
                        StockName = kesim.UrunAdi ?? "Karkas Sığır/Kuzu",
                        Quantity = (kesim.Miktar ?? 0) > 0 ? (kesim.Miktar ?? 0) : kesim.KarkasAgirlik,
                        CompanyName = kesim.UreticiAdi ?? "Öz Üretim (Kesim)",
                        ExpiryDate = kesim.KesimTarihi.AddDays(7),
                        DepoId = 1,
                        AktifMi = kesim.Status != "Sold"
                    });
                }

                return NotFound("Lot bulunamadı!");
            }

            var depo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == label.DepoId);
            return Ok(new LabelDto.ProductLabelResponseDto
            {
                Id = label.Id,
                LotNo = label.LotNo,
                StockName = label.StockName,
                Quantity = label.Quantity,
                DepoId = label.DepoId,
                DepoAdi = depo?.DepoAdi ?? $"Depo-{label.DepoId}",
                CreatedAt = label.CreatedAt,
                AktifMi = label.AktifMi,
                Barcod = label.Barcod,
                GoodsReceiptId = label.GoodsReceiptId,
                ParentLotNo = label.ParentLotNo,
                CompanyName = label.CompanyName,
                ExpiryDate = label.ExpiryDate
            });
        }
    
        public async Task<IActionResult> Index()
        {
            // Fetch product labels
            var labels = await _context.ProductLabels.ToListAsync();

            // Map to response Dto list
            var modelList = new List<LabelDto.ProductLabelResponseDto>();
            foreach (var label in labels)
            {
                var depo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == label.DepoId);
                modelList.Add(new LabelDto.ProductLabelResponseDto
                {
                    Id = label.Id,
                    LotNo = label.LotNo,
                    StockName = label.StockName,
                    Quantity = label.Quantity,
                    DepoId = label.DepoId,
                    DepoAdi = depo?.DepoAdi ?? $"Depo-{label.DepoId}",
                    CreatedAt = label.CreatedAt,
                    AktifMi = label.AktifMi,
                    Barcod = label.Barcod,
                    GoodsReceiptId = label.GoodsReceiptId,
                    ParentLotNo = label.ParentLotNo,
                    CompanyName = label.CompanyName,
                    ExpiryDate = label.ExpiryDate,
                    SourceType = "Etiket",
                    Sorumlu = label.Sorumlu
                });
            }

            var dList = await _context.Depos.ToListAsync();

            // Fetch goods receipt entries dynamically to merge them as traceable items
            var receipts = await _context.GoodsReceipts.ToListAsync();
            foreach (var r in receipts)
            {
                var resolvedDepoId = r.DepoId ?? dList.FirstOrDefault(d => d.DepoAdi == r.DepoAdi)?.DepoId ?? 1;
                modelList.Add(new LabelDto.ProductLabelResponseDto
                {
                    Id = r.Id,
                    LotNo = string.IsNullOrWhiteSpace(r.LotNo) ? $"GR-LOT-{r.Id}" : r.LotNo,
                    StockName = r.StockName ?? "Belirtilmemiş Ürün",
                    Quantity = r.Quantity,
                    DepoId = resolvedDepoId,
                    DepoAdi = r.DepoAdi ?? "Mal Kabul Giriş",
                    CreatedAt = r.AcceptanceDate ?? r.CreatedAt ?? DateTime.Now,
                    AktifMi = r.AcceptanceStatus == "Accepted",
                    Barcod = r.Barcod ?? r.LotNo ?? $"GR-LOT-{r.Id}",
                    GoodsReceiptId = r.Id,
                    ParentLotNo = null,
                    CompanyName = r.CompanyName ?? "Bilinmeyen Tedarikçi",
                    ExpiryDate = r.ExpiryDate,
                    SourceType = "Mal Kabul"
                });
            }

            // Fetch slaughter records dynamically to merge
            var slaughters = await _context.Slaughters.ToListAsync();
            foreach (var s in slaughters)
            {
                var resolvedDepoId = dList.FirstOrDefault(d => d.DepoAdi == "Kesim Deposu")?.DepoId ?? 1;
                modelList.Add(new LabelDto.ProductLabelResponseDto
                {
                    Id = s.Id,
                    LotNo = string.IsNullOrWhiteSpace(s.KupeNo) ? $"SL-LOT-{s.Id}" : s.KupeNo,
                    StockName = s.UrunAdi ?? "Karkas Sığır/Kuzu",
                    Quantity = (s.Miktar ?? 0) > 0 ? (s.Miktar ?? 0) : s.KarkasAgirlik,
                    DepoId = resolvedDepoId,
                    DepoAdi = "Kesim Deposu",
                    CreatedAt = s.KesimTarihi,
                    AktifMi = s.Status != "Sold",
                    Barcod = s.KupeNo ?? $"SL-LOT-{s.Id}",
                    ParentLotNo = s.ParentBatchNo,
                    CompanyName = s.UreticiAdi ?? "Öz Üretim (Kesim)",
                    ExpiryDate = s.KesimTarihi.AddDays(7),
                    SourceType = "Slaughter",
                    AnimalBreed = s.HayvanCinsi
                });
            }

            // Fetch product preparations dynamically to merge
            var preparations = await _context.ProductPreparations.ToListAsync();
            foreach (var p in preparations)
            {
                modelList.Add(new LabelDto.ProductLabelResponseDto
                {
                    Id = p.Id,
                    LotNo = string.IsNullOrWhiteSpace(p.BatchNo) ? $"PREP-LOT-{p.Id}" : p.BatchNo,
                    StockName = p.ProductName ?? "Hazırlanan Ürün",
                    Quantity = (double)p.TotalAmount,
                    DepoId = p.DepoId ?? 1,
                    DepoAdi = "Üretim Deposu",
                    CreatedAt = p.CreatedAt,
                    AktifMi = true,
                    Barcod = p.BatchNo ?? $"PREP-LOT-{p.Id}",
                    ParentLotNo = "URETIM",
                    CompanyName = "Kendi Üretim (Hazırlık)",
                    ExpiryDate = DateTime.Now.AddDays(7),
                    SourceType = "Üretim"
                });
            }

            // Fetch anlik stok entries dynamically to merge (avoid duplicates by checking lotNo)
            var existingLots = new HashSet<string>(modelList.Select(m => m.LotNo), StringComparer.OrdinalIgnoreCase);
            var stocks = await _context.AnlikStoks.ToListAsync();
            foreach (var s in stocks)
            {
                if (!string.IsNullOrEmpty(s.LotNo) && !existingLots.Contains(s.LotNo))
                {
                    var resolvedDepoId = dList.FirstOrDefault(d => d.DepoAdi == s.DepoAdi)?.DepoId ?? 1;
                    modelList.Add(new LabelDto.ProductLabelResponseDto
                    {
                        Id = s.Id,
                        LotNo = s.LotNo,
                        StockName = s.StockName,
                        Quantity = s.Quantity,
                        DepoId = resolvedDepoId,
                        DepoAdi = s.DepoAdi ?? "Depo",
                        CreatedAt = s.CreatedAt ?? DateTime.Now,
                        AktifMi = true,
                        Barcod = s.Barcod ?? s.LotNo,
                        ParentLotNo = null,
                        CompanyName = s.CompanyName ?? "Tarsan",
                        ExpiryDate = s.ExpiryDate ?? DateTime.Now.AddDays(7),
                        SourceType = "Anlık Stok"
                    });
                }
            }

            // Fetch Shipments dynamically to merge
            var shipments = await _context.Shipments.ToListAsync();
            foreach (var s in shipments)
            {
                modelList.Add(new LabelDto.ProductLabelResponseDto
                {
                    Id = s.Id,
                    LotNo = string.IsNullOrWhiteSpace(s.BatchNo) ? (s.TraceabilityBarcode ?? $"SH-LOT-{s.Id}") : s.BatchNo,
                    StockName = s.ProductName ?? "Sevk Edilen Ürün",
                    Quantity = (double)(s.Quantity ?? 0),
                    DepoId = null, // Shipped
                    DepoAdi = "Sevk Edildi: " + (s.CustomerName ?? "Müşteri"),
                    CreatedAt = s.Date,
                    AktifMi = false,
                    Barcod = s.TraceabilityBarcode ?? s.BatchNo ?? $"SH-LOT-{s.Id}",
                    ParentLotNo = s.BatchNo,
                    CompanyName = s.CustomerName ?? "Müşteri",
                    ExpiryDate = s.ExpiryDate,
                    SourceType = "Sevkiyat"
                });
            }

            // Populate ViewBags
            var depos = await _context.Depos.ToListAsync();
            ViewBag.Depos = depos.Select(d => new ResultDepoDto
            {
                DepoId = d.DepoId,
                DepoAdi = d.DepoAdi
            }).ToList();

            // Goods receipts for the selection dropdown list
            ViewBag.GoodsReceipts = receipts.Select(r => new
            {
                Id = r.Id,
                StockName = r.StockName,
                CompanyName = r.CompanyName
            }).ToList();

            // Fetch stocks dynamically for the Ürün Seçimi auto-complete
            var stocksGlobal = await _context.AnlikStoks.ToListAsync();
            ViewBag.Stocks = stocksGlobal.Select(s => new
            {
                Id = s.Id,
                StockName = s.StockName,
                StockKodu = s.StockKodu ?? "",
                GrupName = s.GrupName ?? "",
               
            }).ToList();

            // Fetch distinct product names dynamically from AnlikStok
            var anlikStokProducts = await _context.AnlikStoks
                .Select(s => s.StockName)
                .Distinct()
                .OrderBy(name => name)
                .ToListAsync();
            ViewBag.AnlikStokProducts = anlikStokProducts;

            // Fetch customers dynamically from SQLite / SQL Server Customer(s) table dynamically
            var customersList = new List<string>();
            try
            {
                var conn = _context.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();

                // Attempt 1: Query "Customers" table with "CustomerName" column
                try
                {
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT DISTINCT CustomerName FROM Customers WHERE CustomerName IS NOT NULL AND CustomerName != ''";
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                customersList.Add(reader.GetValue(0).ToString());
                            }
                        }
                    }
                }
                catch { }

                // Attempt 2: Query "Customers" table with "Name" column
                if (customersList.Count == 0)
                {
                    try
                    {
                        using (var cmd = conn.CreateCommand())
                        {
                            cmd.CommandText = "SELECT DISTINCT Name FROM Customers WHERE Name IS NOT NULL AND Name != ''";
                            using (var reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    customersList.Add(reader.GetValue(0).ToString());
                                }
                            }
                        }
                    }
                    catch { }
                }

                // Attempt 3: Query "Customer" table with "CustomerName" column
                if (customersList.Count == 0)
                {
                    try
                    {
                        using (var cmd = conn.CreateCommand())
                        {
                            cmd.CommandText = "SELECT DISTINCT CustomerName FROM Customer WHERE CustomerName IS NOT NULL AND CustomerName != ''";
                            using (var reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    customersList.Add(reader.GetValue(0).ToString());
                                }
                            }
                        }
                    }
                    catch { }
                }

                // Attempt 4: Query "Customer" table with "Name" column
                if (customersList.Count == 0)
                {
                    try
                    {
                        using (var cmd = conn.CreateCommand())
                        {
                            cmd.CommandText = "SELECT DISTINCT Name FROM Customer WHERE Name IS NOT NULL AND Name != ''";
                            using (var reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    customersList.Add(reader.GetValue(0).ToString());
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }

            // Attempt 5: Fallback to Orders and Shipments tables if still empty
            if (customersList.Count == 0)
            {
                try
                {
                    var ordersCustomers = _context.Customers
                        .Select(o => o.CustomerName)
                        .Distinct()
                        .ToList();
                    customersList.AddRange(ordersCustomers.Where(n => !string.IsNullOrWhiteSpace(n)));
                }
                catch { }

                try
                {
                    var shipmentsCustomers = _context.Shipments
                        .Select(s => s.CustomerName)
                        .Distinct()
                        .ToList();
                    customersList.AddRange(shipmentsCustomers.Where(n => !string.IsNullOrWhiteSpace(n)));
                }
                catch { }
            }

            // Attempt 6: Fallback to high-quality default seeds
            if (customersList.Count == 0)
            {
                customersList = new List<string> { "TARSAN ET ENTEGRE", "GÜNEŞ ET MARKET", "METRO MARKET", "MİGROS" };
            }

            ViewBag.Customers = customersList.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList();

            modelList = modelList.OrderByDescending(m => m.CreatedAt).ToList();
            return View(modelList);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateManualLabelRequest request)
        {
            if (request == null || request.GoodsReceiptId <= 0)
            {
                return BadRequest("Geçersiz mal kabul kaydı.");
            }

            var receipt = await _context.GoodsReceipts.FindAsync(request.GoodsReceiptId);
            if (receipt == null)
            {
                return NotFound("Mal kabul kaydı bulunamadı.");
            }

            string lotNo = receipt.LotNo ?? $"GR-{receipt.Id}-{DateTime.Now:fff}";

            var label = new ProductLabel
            {
                GoodsReceiptId = receipt.Id,
                LotNo = lotNo,
                StockName = receipt.StockName,
                Quantity = request.Quantity,
                DepoId = request.DepoId,
                CreatedAt = DateTime.Now,
                AktifMi = true,
                Barcod = receipt.Barcod ?? lotNo,
                CompanyName = receipt.CompanyName,
                ExpiryDate = receipt.ExpiryDate
            };
            _context.ProductLabels.Add(label);
            await _context.SaveChangesAsync();

            var targetDepo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == request.DepoId);
            string depoName = targetDepo?.DepoAdi ?? "Depo";

            var transfer = new Transfer
            {
                ProductLabelId = label.Id,
                DepoId = request.DepoId,
                Tarih = DateTime.Now,
                Islem = "Mal Kabul / Giriş",
                Quantity = request.Quantity,
                StockName = receipt.StockName,
                DepoAdi = depoName
            };
            _context.Transfers.Add(transfer);

            var stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == lotNo);
            if (stok != null)
            {
                stok.Quantity += request.Quantity;
            }
            else
            {
                stok = new AnlikStok
                {
                    StockName = receipt.StockName,
                    StockKodu = receipt.StockKodu ?? "1001",
                    Barcod = receipt.Barcod ?? lotNo,
                    LotNo = lotNo,
                    Quantity = request.Quantity,
                    DepoAdi = depoName,
                    GrupName = receipt.GrupName ?? "Hammadde",
                    CreatedAt = DateTime.Now,
                    CompanyName = receipt.CompanyName,
                    ExpiryDate = receipt.ExpiryDate
                };
                _context.AnlikStoks.Add(stok);
            }

            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpPost]
        public async Task<IActionResult> CreateManual([FromBody] CreateManualLabelRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.StockName))
            {
                return BadRequest("Geçersiz manual etiket verisi.");
            }

            string lotNo = string.IsNullOrWhiteSpace(request.LotNo)
                ? DateTime.Now.ToString("yyyyMMdd-HHmm")
                : request.LotNo.Trim();

            // Check if LotNo already exists
            var existingLabel = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == lotNo);
            if (existingLabel != null)
            {
                existingLabel.Quantity = request.Quantity;
                existingLabel.DepoId = request.DepoId;
                existingLabel.StockName = request.StockName;
                existingLabel.CompanyName = request.CompanyName;
                existingLabel.ExpiryDate = request.ExpiryDate;
                if (request.CreatedAt.HasValue) existingLabel.CreatedAt = request.CreatedAt.Value;

                var transfer = await _context.Transfers.FirstOrDefaultAsync(x => x.ProductLabelId == existingLabel.Id && x.Islem.Contains("Giriş"));
                if (transfer != null)
                {
                    transfer.Quantity = request.Quantity;
                    transfer.StockName = request.StockName;
                }

                var stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == lotNo);
                if (stok != null)
                {
                    stok.Quantity = request.Quantity;
                    stok.StockName = request.StockName;
                    stok.CompanyName = request.CompanyName;
                    stok.ExpiryDate = request.ExpiryDate;
                }

                await _context.SaveChangesAsync();
                return Ok(new { success = true, lotNo = lotNo, updated = true });
            }

            var label = new ProductLabel
            {
                LotNo = lotNo,
                StockName = request.StockName,
                Quantity = request.Quantity,
                DepoId = request.DepoId,
                CreatedAt = request.CreatedAt ?? DateTime.Now,
                AktifMi = true,
                Barcod = lotNo,
                CompanyName = string.IsNullOrWhiteSpace(request.CompanyName) ? "Tarsan" : request.CompanyName,
                ExpiryDate = request.ExpiryDate ?? DateTime.Now.AddDays(7)
            };
            _context.ProductLabels.Add(label);
            await _context.SaveChangesAsync();

            var targetDepo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == request.DepoId);
            string depoName = targetDepo?.DepoAdi ?? "Depo";

            var transferEntry = new Transfer
            {
                ProductLabelId = label.Id,
                DepoId = request.DepoId,
                Tarih = DateTime.Now,
                Islem = "Manuel Giriş / Tartım",
                Quantity = request.Quantity,
                StockName = request.StockName,
                DepoAdi = depoName
            };
            _context.Transfers.Add(transferEntry);

            var existingAnlik = await _context.AnlikStoks
                .FirstOrDefaultAsync(x => x.StockName != null && x.StockName.ToLower() == request.StockName.ToLower());
            if (existingAnlik != null)
            {
                existingAnlik.Quantity += request.Quantity;
                existingAnlik.ExpiryDate = request.ExpiryDate ?? DateTime.Now.AddDays(7);
            }
            else
            {
                var anlikStok = new AnlikStok
                {
                    StockName = request.StockName,
                    StockKodu = "M1001",
                    Barcod = lotNo,
                    LotNo = lotNo,
                    Quantity = request.Quantity,
                    DepoAdi = depoName,
                    GrupName = "Mamul",
                    CreatedAt = DateTime.Now,
                    CompanyName = string.IsNullOrWhiteSpace(request.CompanyName) ? "Tarsan" : request.CompanyName,
                    ExpiryDate = request.ExpiryDate ?? DateTime.Now.AddDays(7)
                };
                _context.AnlikStoks.Add(anlikStok);
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true, lotNo = lotNo });
        }

        [HttpPost]
        public async Task<IActionResult> Delete(string lotNo)
        {
            var label = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == lotNo);
            if (label != null)
            {
                _context.ProductLabels.Remove(label);

                var transfers = _context.Transfers.Where(x => x.ProductLabelId == label.Id);
                _context.Transfers.RemoveRange(transfers);

                var stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == lotNo)
                    ?? await _context.AnlikStoks.FirstOrDefaultAsync(x => x.StockName != null && x.StockName.ToLower() == label.StockName.ToLower());
                if (stok != null)
                {
                    stok.Quantity -= label.Quantity;
                    if (stok.Quantity <= 0)
                    {
                        _context.AnlikStoks.Remove(stok);
                    }
                }

                await _context.SaveChangesAsync();
            }
            return Ok();
        }

        [HttpPost]
        public async Task<IActionResult> Transfer(string LotNo, int DepoId, string? NewLotNo = null, double? Quantity = null, string? StockName = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(LotNo))
                {
                    return BadRequest("Geçersiz Lot No");
                }

                var targetDepo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == DepoId);
                string depoName = targetDepo?.DepoAdi ?? "Depo";

                ProductLabel label = null;
                GoodsReceipt receipt = null;
                ProductPreparation prep = null;
                AnlikStok stok = null;
              
                Slaughter slaughter = null;
                ShipmentControl shipment = null;

                // 1. Resolve label first by LotNo/Barcode
                label = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == LotNo || x.Barcod == LotNo);

                // 2. Resolve other entities, parsing virtual prefixes if any
                if (LotNo.StartsWith("GR-LOT-") && int.TryParse(LotNo.Substring(7), out int grId))
                {
                    receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.Id == grId);
                }
                else
                {
                    receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.LotNo == LotNo || x.Barcod == LotNo);
                }

                if (LotNo.StartsWith("PREP-LOT-") && int.TryParse(LotNo.Substring(9), out int prepId))
                {
                    prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.Id == prepId);
                }
                else
                {
                    prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == LotNo);
                }

                if (LotNo.StartsWith("SL-LOT-") && int.TryParse(LotNo.Substring(7), out int slId))
                {
                    slaughter = await _context.Slaughters.FirstOrDefaultAsync(x => x.Id == slId);
                }
                else
                {
                    slaughter = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == LotNo);
                }

                if (LotNo.StartsWith("SH-LOT-") && int.TryParse(LotNo.Substring(7), out int shId))
                {
                    shipment = await _context.Shipments.FirstOrDefaultAsync(x => x.Id == shId);
                }
                else
                {
                    shipment = await _context.Shipments.FirstOrDefaultAsync(x => x.BatchNo == LotNo || x.TraceabilityBarcode == LotNo);
                }

                stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == LotNo || x.Barcod == LotNo);

                string originalLotNo = LotNo;
                string stockName = "Bilinmeyen Ürün";
                double currentLotQty = 0;

                if (label != null) stockName = label.StockName ?? stockName;
                else if (receipt != null) stockName = receipt.StockName ?? stockName;
                else if (prep != null) stockName = prep.ProductName ?? stockName;
                else if (slaughter != null) stockName = slaughter.UrunAdi ?? "Karkas Sığır/Kuzu";
                else if (shipment != null) stockName = shipment.ProductName ?? "Sevk Edilen Ürün";
                else if (stok != null) stockName = stok.StockName ?? stockName;

                if (!string.IsNullOrWhiteSpace(StockName))
                {
                    stockName = StockName.Trim();
                }

                if (label != null)
                {
                    originalLotNo = label.LotNo ?? LotNo;
                    label.StockName = stockName;
                    currentLotQty = label.Quantity;

                    if (!string.IsNullOrWhiteSpace(NewLotNo) && NewLotNo != originalLotNo)
                    {
                        if (string.IsNullOrEmpty(label.ParentLotNo))
                        {
                            label.ParentLotNo = originalLotNo;
                        }
                        label.LotNo = NewLotNo;
                        label.Barcod = NewLotNo;
                    }

                    label.DepoId = DepoId;
                    if (Quantity.HasValue)
                    {
                        label.Quantity = Quantity.Value;
                        currentLotQty = Quantity.Value;
                    }
                }

                if (receipt != null)
                {
                    originalLotNo = receipt.LotNo ?? LotNo;
                    receipt.StockName = stockName;
                    currentLotQty = receipt.Quantity;

                    receipt.DepoId = DepoId;
                    receipt.DepoAdi = depoName;
                    if (Quantity.HasValue)
                    {
                        receipt.Quantity = Quantity.Value;
                        currentLotQty = Quantity.Value;
                    }

                    if (!string.IsNullOrWhiteSpace(NewLotNo) && NewLotNo != originalLotNo)
                    {
                        receipt.LotNo = NewLotNo;
                        receipt.Barcod = NewLotNo;
                    }
                }

                if (prep != null)
                {
                    originalLotNo = prep.BatchNo ?? LotNo;
                    prep.ProductName = stockName;
                    currentLotQty = (double)prep.TotalAmount;

                    prep.DepoId = DepoId;
                    if (Quantity.HasValue)
                    {
                        prep.TotalAmount = (decimal)Quantity.Value;
                        currentLotQty = Quantity.Value;
                    }

                    if (!string.IsNullOrWhiteSpace(NewLotNo) && NewLotNo != originalLotNo)
                    {
                        prep.BatchNo = NewLotNo;
                    }
                }

                if (slaughter != null)
                {
                    originalLotNo = slaughter.KupeNo ?? LotNo;
                    slaughter.UrunAdi = stockName;
                    currentLotQty = (slaughter.Miktar ?? 0) > 0 ? (slaughter.Miktar ?? 0) : slaughter.KarkasAgirlik;
                    if (Quantity.HasValue)
                    {
                        slaughter.Miktar = Quantity.Value;
                        currentLotQty = Quantity.Value;
                    }
                    if (!string.IsNullOrWhiteSpace(NewLotNo) && NewLotNo != originalLotNo)
                    {
                        slaughter.KupeNo = NewLotNo;
                    }
                }

                if (shipment != null)
                {
                    originalLotNo = shipment.BatchNo ?? shipment.TraceabilityBarcode ?? LotNo;
                    shipment.ProductName = stockName;
                    currentLotQty = (double)(shipment.Quantity ?? 0);
                    if (Quantity.HasValue)
                    {
                        shipment.Quantity = Convert.ToInt64(Quantity.Value);
                        currentLotQty = Quantity.Value;
                    }
                    if (!string.IsNullOrWhiteSpace(NewLotNo) && NewLotNo != originalLotNo)
                    {
                        shipment.BatchNo = NewLotNo;
                    }
                }

                if (stok != null)
                {
                    stok.StockName = stockName;
                    if (currentLotQty <= 0) currentLotQty = stok.Quantity;

                    stok.DepoAdi = depoName;
                    if (Quantity.HasValue)
                    {
                        stok.Quantity = Quantity.Value;
                        currentLotQty = Quantity.Value;
                    }
                    if (!string.IsNullOrWhiteSpace(NewLotNo) && NewLotNo != originalLotNo)
                    {
                        stok.LotNo = NewLotNo;
                        stok.Barcod = NewLotNo;
                    }
                }

                //if (stockGlobal != null)
                //{
                //    stockGlobal.StockName = stockName;
                //    stockGlobal.DepoAdi = depoName;
                //    if (Quantity.HasValue)
                //    {
                //        stockGlobal.Quantity = Quantity.Value;
                //        currentLotQty = Quantity.Value;
                //    }
                //    if (!string.IsNullOrWhiteSpace(NewLotNo) && NewLotNo != originalLotNo)
                //    {
                //        stockGlobal.LotNo = NewLotNo;
                //        stockGlobal.Barcod = NewLotNo;
                //    }
                //}

                if (label == null)
                {
                    string finalLotNo = !string.IsNullOrWhiteSpace(NewLotNo) ? NewLotNo : originalLotNo;
                    label = new ProductLabel
                    {
                        LotNo = finalLotNo,
                        Barcod = finalLotNo,
                        StockName = stockName,
                        Quantity = Quantity.HasValue ? Quantity.Value : currentLotQty,
                        //Unit = "KG",
                        DepoId = DepoId,
                        ParentLotNo = prep != null ? "URETIM" : (receipt != null ? "MALKABUL" : (slaughter != null ? "KESIM" : null)),
                        CreatedAt = DateTime.Now,
                        AktifMi = true
                    };
                    _context.ProductLabels.Add(label);
                    await _context.SaveChangesAsync();
                }

                // Create transfer log entry
                var transfer = new Transfer
                {
                    ProductLabelId = label.Id,
                    DepoId = DepoId,
                    Tarih = DateTime.Now,
                    Islem = "Transfer",
                    Quantity = Quantity.HasValue ? Quantity.Value : currentLotQty,
                    StockName = stockName,
                    DepoAdi = depoName
                };
                _context.Transfers.Add(transfer);

                await _context.SaveChangesAsync();
                return Ok();
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateException dbEx)
            {
                var innerMsg = dbEx.InnerException?.Message ?? "No inner exception";
                Console.Error.WriteLine($"[LabelController] DB Update Error during Transfer: {dbEx.Message}. Inner: {innerMsg}. StackTrace: {dbEx.StackTrace}");
                return StatusCode(500, $"Transfer veritabanı hatası: {dbEx.Message} -> {innerMsg}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[LabelController] Error during Transfer: {ex.Message}. Inner: {ex.InnerException?.Message}. StackTrace: {ex.StackTrace}");
                return StatusCode(500, $"Transfer hatası: {ex.Message} -> {ex.InnerException?.Message}");
            }
        }

        [HttpPost]
        public async Task<IActionResult> BulkTransfer(List<string> lotNos, int depoId)
        {
            if (lotNos == null || !lotNos.Any())
            {
                return BadRequest("Transfer edilecek Lot numarası seçilmedi.");
            }

            try
            {
                var targetDepo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == depoId);
                if (targetDepo == null)
                {
                    return BadRequest("Hedef depo bulunamadı.");
                }
                string depoName = targetDepo.DepoAdi ?? "Depo";

                foreach (var lotNo in lotNos)
                {
                    if (string.IsNullOrWhiteSpace(lotNo)) continue;

                    ProductLabel label = null;
                    GoodsReceipt receipt = null;
                    ProductPreparation prep = null;
                    AnlikStok stok = null;
                 
                    Slaughter slaughter = null;
                    ShipmentControl shipment = null;

                    // 1. Resolve label first by lotNo/Barcode
                    label = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);

                    // 2. Resolve other entities, parsing virtual prefixes if any
                    if (lotNo.StartsWith("GR-LOT-") && int.TryParse(lotNo.Substring(7), out int grId))
                    {
                        receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.Id == grId);
                    }
                    else
                    {
                        receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);
                    }

                    if (lotNo.StartsWith("PREP-LOT-") && int.TryParse(lotNo.Substring(9), out int prepId))
                    {
                        prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.Id == prepId);
                    }
                    else
                    {
                        prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == lotNo);
                    }

                    if (lotNo.StartsWith("SL-LOT-") && int.TryParse(lotNo.Substring(7), out int slId))
                    {
                        slaughter = await _context.Slaughters.FirstOrDefaultAsync(x => x.Id == slId);
                    }
                    else
                    {
                        slaughter = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == lotNo);
                    }

                    if (lotNo.StartsWith("SH-LOT-") && int.TryParse(lotNo.Substring(7), out int shId))
                    {
                        shipment = await _context.Shipments.FirstOrDefaultAsync(x => x.Id == shId);
                    }
                    else
                    {
                        shipment = await _context.Shipments.FirstOrDefaultAsync(x => x.BatchNo == lotNo || x.TraceabilityBarcode == lotNo);
                    }

                    stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);

                    string originalLotNo = lotNo;
                    string stockName = "Bilinmeyen Ürün";
                    double currentLotQty = 0;

                    if (label != null)
                    {
                        originalLotNo = label.LotNo ?? lotNo;

                        stockName = !string.IsNullOrWhiteSpace(label.StockName)
                            ? label.StockName
                            : stok?.StockName ?? receipt?.StockName ?? prep?.ProductName ?? stockName;

                        currentLotQty = label.Quantity > 0
                            ? label.Quantity
                            : stok?.Quantity ?? receipt?.Quantity ?? 0;

                        label.DepoId = depoId;
                    }
                    else if (receipt != null)
                    {
                        originalLotNo = receipt.LotNo ?? lotNo;
                        stockName = receipt.StockName ?? stockName;
                        currentLotQty = receipt.Quantity;
                        receipt.DepoId = depoId;
                        receipt.DepoAdi = depoName;
                    }
                    else if (prep != null)
                    {
                        originalLotNo = prep.BatchNo ?? lotNo;
                        stockName = prep.ProductName ?? stockName;
                        currentLotQty = (double)prep.TotalAmount;
                        prep.DepoId = depoId;
                    }
                    else if (slaughter != null)
                    {
                        originalLotNo = slaughter.KupeNo ?? lotNo;
                        stockName = slaughter.UrunAdi ?? "Karkas Sığır/Kuzu";
                        currentLotQty = (slaughter.Miktar ?? 0) > 0 ? (slaughter.Miktar ?? 0) : slaughter.KarkasAgirlik;
                    }
                    else if (shipment != null)
                    {
                        originalLotNo = shipment.BatchNo ?? shipment.TraceabilityBarcode ?? lotNo;
                        stockName = shipment.ProductName ?? "Sevk Edilen Ürün";
                        currentLotQty = (double)(shipment.Quantity ?? 0);
                    }
                    else if (stok != null)
                    {
                        originalLotNo = stok.LotNo ?? lotNo;
                        stockName = stok.StockName ?? stockName;
                        currentLotQty = stok.Quantity;
                        stok.DepoAdi = depoName;
                    }
                  

                    // Synchronize name and location properties on associated stock and anlikstok records as well
                    if (stok != null)
                    {
                        stok.StockName = stockName;
                        stok.DepoAdi = depoName;
                        if (currentLotQty <= 0) currentLotQty = stok.Quantity;
                    }

                  

                    if (label == null)
                    {
                        label = new ProductLabel
                        {
                            LotNo = originalLotNo,
                            Barcod = originalLotNo,
                            StockName = stockName,
                            Quantity = currentLotQty,
                            //Unit = "KG",
                            DepoId = depoId,
                            ParentLotNo = prep != null ? "URETIM" : (receipt != null ? "MALKABUL" : (slaughter != null ? "KESIM" : null)),
                            CreatedAt = DateTime.Now,
                            AktifMi = true
                        };
                        _context.ProductLabels.Add(label);
                        await _context.SaveChangesAsync();
                    }

                    var transferLog = new Transfer
                    {
                        ProductLabelId = label.Id,
                        DepoId = depoId,
                        Tarih = DateTime.Now,
                        Islem = "Transfer",
                        Quantity = currentLotQty,
                        StockName = stockName,
                        DepoAdi = depoName
                    };
                    _context.Transfers.Add(transferLog);
                }

                await _context.SaveChangesAsync();
                return Ok();
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Toplu transfer hatası: {ex.Message}");
            }
        }

        [HttpPost("api/LabelMvc/print-argox/{lotNo}")]
        public async Task<IActionResult> PrintArgoxLabel(string lotNo)
        {
            if (string.IsNullOrWhiteSpace(lotNo)) return BadRequest("LotNo boş");
            lotNo = lotNo.Trim();

            // 1. Search in ProductLabels
            var label = await _context.ProductLabels
                .FirstOrDefaultAsync(x => x.LotNo == lotNo);

            if (label != null)
            {
                var depoName = "Soğuk Depo";
                var depo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == label.DepoId);
                if (depo != null) depoName = depo.DepoAdi;

                var command = _printService.GenerateGeneralPplbCommand(
                    label.LotNo,
                    label.StockName,
                    label.Quantity,
                    label.CompanyName ?? "Tarsan",
                    depoName,
                    label.ExpiryDate,
                    label.Icindekiler ?? "",
                    label.AlerjenBilgisi ?? ""
                );

                _printService.LogPrintJob(command, label.Id, "ProductLabel");
                return Ok(new { success = true, command = command });
            }

            // 2. Fallback to GoodsReceipt
            var receipt = await _context.GoodsReceipts
                .FirstOrDefaultAsync(x => x.LotNo == lotNo);

            if (receipt != null)
            {
                var command = _printService.GenerateGeneralPplbCommand(
                    receipt.LotNo,
                    receipt.StockName,
                    receipt.Quantity,
                    receipt.CompanyName ?? "Dış Tedarikçi",
                    receipt.DepoAdi ?? "Mal Kabul Depo",
                    receipt.ExpiryDate,
                    "",
                    receipt.AllergenInfo ?? ""
                );

                _printService.LogPrintJob(command, receipt.Id, "GoodsReceipt");
                return Ok(new { success = true, command = command });
            }

            // 3. Fallback to Slaughter (Kesim)
            var kesim = await _context.Slaughters
                .FirstOrDefaultAsync(x => x.KupeNo == lotNo);

            if (kesim != null)
            {
                var command = _printService.GenerateGeneralPplbCommand(
                    kesim.KupeNo ?? $"SL-{kesim.Id}",
                    kesim.UrunAdi ?? "Karkas Sığır/Kuzu",
                    (kesim.Miktar ?? 0) > 0 ? (kesim.Miktar ?? 0) : kesim.KarkasAgirlik,
                    kesim.UreticiAdi ?? "Öz Üretim (Kesim)",
                    "Kesim Deposu",
                    kesim.KesimTarihi.AddDays(7),
                    "",
                    ""
                );

                _printService.LogPrintJob(command, kesim.Id, "Slaughter");
                return Ok(new { success = true, command = command });
            }

            // 5. Fallback to AnlikStok
            var stock = await _context.AnlikStoks
                .FirstOrDefaultAsync(x => x.LotNo == lotNo);

            if (stock != null)
            {
                var command = _printService.GenerateGeneralPplbCommand(
                    stock.LotNo,
                    stock.StockName,
                    stock.Quantity,
                    "Tarsan",
                    stock.DepoAdi ?? "Depo",
                    DateTime.Now.AddDays(7),
                    "",
                    stock.AllergenInfo ?? ""
                );

                _printService.LogPrintJob(command, stock.Id, "AnlikStok");
                return Ok(new { success = true, command = command });
            }

            return NotFound("Lot bulunamadı!");
        }

        private async Task<(DateTime? receptionDate, DateTime? slaughterDate)> GetSourceDatesAsync(string lotNo, string? parentLotNo, int? goodsReceiptId)
        {
            DateTime? receptionDate = null;
            DateTime? slaughterDate = null;

            var baseLotNo = lotNo;
            if (!string.IsNullOrEmpty(lotNo) && lotNo.Contains("-"))
            {
                baseLotNo = lotNo.Split('-')[0];
            }

            var baseParentLotNo = parentLotNo;
            if (!string.IsNullOrEmpty(parentLotNo) && parentLotNo.Contains("-"))
            {
                baseParentLotNo = parentLotNo.Split('-')[0];
            }

            if (goodsReceiptId.HasValue)
            {
                var gr = await _context.GoodsReceipts.FindAsync(goodsReceiptId.Value);
                if (gr != null)
                {
                    receptionDate = gr.AcceptanceDate;
                }
            }

            if (receptionDate == null)
            {
                var gr = await _context.GoodsReceipts.FirstOrDefaultAsync(x =>
                    x.LotNo == lotNo || x.Barcod == lotNo ||
                    x.LotNo == baseLotNo || x.Barcod == baseLotNo ||
                    (!string.IsNullOrEmpty(parentLotNo) && (x.LotNo == parentLotNo || x.Barcod == parentLotNo)) ||
                    (!string.IsNullOrEmpty(baseParentLotNo) && (x.LotNo == baseParentLotNo || x.Barcod == baseParentLotNo))
                );
                if (gr != null)
                {
                    receptionDate = gr.AcceptanceDate;
                }
            }

            var ksm = await _context.Kesimler.FirstOrDefaultAsync(x =>
                x.BatchNo == lotNo || x.Barcode == lotNo ||
                x.BatchNo == baseLotNo || x.Barcode == baseLotNo ||
                (!string.IsNullOrEmpty(parentLotNo) && (x.BatchNo == parentLotNo || x.Barcode == parentLotNo)) ||
                (!string.IsNullOrEmpty(baseParentLotNo) && (x.BatchNo == baseParentLotNo || x.Barcode == baseParentLotNo))
            );
            if (ksm != null)
            {
                slaughterDate = ksm.SlaughterDate;
                if (receptionDate == null)
                {
                    receptionDate = ksm.ReceptionDate;
                }
            }

            if (slaughterDate == null)
            {
                var slRec = await _context.SlaughterRecords.FirstOrDefaultAsync(x =>
                    x.BatchNo == lotNo || x.Barcode == lotNo ||
                    x.BatchNo == baseLotNo || x.Barcode == baseLotNo ||
                    (!string.IsNullOrEmpty(parentLotNo) && (x.BatchNo == parentLotNo || x.Barcode == parentLotNo)) ||
                    (!string.IsNullOrEmpty(baseParentLotNo) && (x.BatchNo == baseParentLotNo || x.Barcode == baseParentLotNo))
                );
                if (slRec != null)
                {
                    slaughterDate = slRec.SlaughterDate;
                    if (receptionDate == null)
                    {
                        receptionDate = slRec.ReceptionDate;
                    }
                }
            }

            if (slaughterDate == null)
            {
                var slDb = await _context.Slaughters.FirstOrDefaultAsync(x =>
                    x.KupeNo == lotNo || x.ParentBatchNo == lotNo ||
                    x.KupeNo == baseLotNo || x.ParentBatchNo == baseLotNo ||
                    (!string.IsNullOrEmpty(parentLotNo) && (x.KupeNo == parentLotNo || x.ParentBatchNo == parentLotNo)) ||
                    (!string.IsNullOrEmpty(baseParentLotNo) && (x.KupeNo == baseParentLotNo || x.ParentBatchNo == baseParentLotNo))
                );
                if (slDb != null)
                {
                    slaughterDate = slDb.KesimTarihi;
                }
            }

            return (receptionDate, slaughterDate);
        }

        private async Task<string?> GetSourceKupeNoAsync(string lotNo, string? parentLotNo)
        {
            // 1. Check if the lotNo itself contains a hyphen indicating a child lot (e.g., "530627048-P018")
            if (!string.IsNullOrEmpty(lotNo) && lotNo.Contains("-"))
            {
                var parts = lotNo.Split('-');
                var possibleKupe = parts[0];
                var exists = await _context.Slaughters.AnyAsync(x => x.KupeNo == possibleKupe);
                if (exists)
                {
                    return possibleKupe;
                }
            }

            // 2. Check if parentLotNo contains hyphen or is the KupeNo directly
            if (!string.IsNullOrEmpty(parentLotNo))
            {
                if (parentLotNo.Contains("-"))
                {
                    var parts = parentLotNo.Split('-');
                    var possibleKupe = parts[0];
                    var exists = await _context.Slaughters.AnyAsync(x => x.KupeNo == possibleKupe);
                    if (exists)
                    {
                        return possibleKupe;
                    }
                }

                var exactParentExists = await _context.Slaughters.AnyAsync(x => x.KupeNo == parentLotNo);
                if (exactParentExists)
                {
                    return parentLotNo;
                }
            }

            // 3. Directly search in Slaughters
            var sl = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == lotNo || x.ParentBatchNo == lotNo || (!string.IsNullOrEmpty(parentLotNo) && (x.KupeNo == parentLotNo || x.ParentBatchNo == parentLotNo)));
            if (sl != null)
            {
                return sl.KupeNo;
            }

            // 4. Try looking up in Kesimler
            var ksm = await _context.Kesimler.FirstOrDefaultAsync(x => x.BatchNo == lotNo || x.Barcode == lotNo || (!string.IsNullOrEmpty(parentLotNo) && (x.BatchNo == parentLotNo || x.Barcode == parentLotNo)));
            if (ksm != null)
            {
                if (!string.IsNullOrEmpty(ksm.ParentBatchNo))
                {
                    return ksm.ParentBatchNo;
                }
                if (!string.IsNullOrEmpty(ksm.BatchNo))
                {
                    return ksm.BatchNo;
                }
            }

            // 5. Fallback
            return lotNo;
        }

        private async Task EnrichWithShipmentAsync(LabelDto.ProductLabelResponseDto dto)
        {
            if (dto == null) return;
            var shipment = await _context.Shipments
                .FirstOrDefaultAsync(x => x.BatchNo == dto.LotNo || x.TraceabilityBarcode == dto.LotNo);

            if (shipment != null)
            {
                dto.HasShipment = true;
                dto.ShipmentCustomerName = shipment.CustomerName;
                dto.ShipmentDate = shipment.Date;
                dto.ShipmentQuantity = (double?)shipment.Quantity;
                dto.ShipmentDriverName = shipment.DriverName;
                dto.ShipmentNumberPlate = shipment.NumberPlate;
                dto.ShipmentId = shipment.Id;
            }
        }

        [HttpGet("api/LabelMvc/barcode/{lotNo}")]
        public async Task<IActionResult> GetBarcode(string lotNo)
        {
            if (string.IsNullOrWhiteSpace(lotNo)) return BadRequest("LotNo boş");
            lotNo = lotNo.Trim();

            // 1. Search in ProductLabels
            var label = await _context.ProductLabels
                .FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);

            if (label != null)
            {
                // Attempt to fetch matching preparation ingredients if it was a produced batch
                var ingredients = new List<LabelDto.IngredientDetailDto>();
                var prep = await _context.ProductPreparations
                    .FirstOrDefaultAsync(x => x.BatchNo == lotNo);

                if (prep != null && !string.IsNullOrEmpty(prep.IngredientsData))
                {
                    try
                    {
                        var list = Newtonsoft.Json.JsonConvert.DeserializeObject<List<IngredientItem>>(prep.IngredientsData);
                        if (list != null)
                        {
                            foreach (var item in list)
                            {
                                ingredients.Add(new LabelDto.IngredientDetailDto
                                {
                                    Name = item.Name,
                                    BatchNo = item.BatchNo,
                                    Amount = (decimal)item.Amount
                                });
                            }
                        }
                    }
                    catch { }
                }

                var dates = await GetSourceDatesAsync(label.LotNo, label.ParentLotNo, label.GoodsReceiptId);
                var responseDto = new LabelDto.ProductLabelResponseDto
                {
                    Id = label.Id,
                    LotNo = label.LotNo,
                    StockName = label.StockName,
                    ParentLotNo = label.ParentLotNo,
                    Quantity = label.Quantity,
                    CompanyName = label.CompanyName ?? "Kendi Üretim",
                    ExpiryDate = label.ExpiryDate ?? DateTime.Now.AddDays(7),
                    ProductionIngredients = ingredients,
                    DepoId = label.DepoId,
                    AktifMi = label.AktifMi,
                    Barcod = label.Barcod,
                    GoodsReceiptId = label.GoodsReceiptId,
                    CreatedAt = label.CreatedAt,
                    ReceptionDate = dates.receptionDate,
                    SlaughterDate = dates.slaughterDate,
                    AnimalBreed = await GetSourceAnimalBreedAsync(label.LotNo, label.ParentLotNo, label.GoodsReceiptId, label.StockName),
                    KupeNo = await GetSourceKupeNoAsync(label.LotNo, label.ParentLotNo)
                };

                await EnrichWithShipmentAsync(responseDto);
                return Ok(responseDto);
            }

            // 2. Fallback to GoodsReceipt
            var receipt = await _context.GoodsReceipts
                .FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);

            if (receipt != null)
            {
                var dates = await GetSourceDatesAsync(receipt.LotNo, null, receipt.Id);
                var responseDto = new LabelDto.ProductLabelResponseDto
                {
                    Id = receipt.Id,
                    LotNo = receipt.LotNo,
                    StockName = receipt.StockName,
                    ParentLotNo = null,
                    Quantity = receipt.Quantity,
                    CompanyName = receipt.CompanyName ?? "Dış Tedarikçi",
                    ExpiryDate = receipt.ExpiryDate ?? DateTime.Now.AddDays(7),
                    ProductionIngredients = new List<LabelDto.IngredientDetailDto>(),
                    DepoId = 1,
                    AktifMi = true,
                    Barcod = receipt.Barcod,
                    GoodsReceiptId = receipt.Id,
                    CreatedAt = receipt.AcceptanceDate ?? receipt.CreatedAt ?? DateTime.Now,
                    ReceptionDate = receipt.AcceptanceDate ?? dates.receptionDate,
                    SlaughterDate = dates.slaughterDate,
                    AnimalBreed = await GetSourceAnimalBreedAsync(receipt.LotNo, null, receipt.Id, receipt.StockName),
                    KupeNo = await GetSourceKupeNoAsync(receipt.LotNo, null)
                };
                await EnrichWithShipmentAsync(responseDto);
                return Ok(responseDto);
            }

            // 3. Fallback to ProductPreparation
            var fallbackPrep = await _context.ProductPreparations
                .FirstOrDefaultAsync(x => x.BatchNo == lotNo);

            if (fallbackPrep != null)
            {
                var ingredients = new List<LabelDto.IngredientDetailDto>();
                if (!string.IsNullOrEmpty(fallbackPrep.IngredientsData))
                {
                    try
                    {
                        var list = Newtonsoft.Json.JsonConvert.DeserializeObject<List<IngredientItem>>(fallbackPrep.IngredientsData);
                        if (list != null)
                        {
                            foreach (var item in list)
                            {
                                ingredients.Add(new LabelDto.IngredientDetailDto
                                {
                                    Name = item.Name,
                                    BatchNo = item.BatchNo,
                                    Amount = (decimal)item.Amount
                                });
                            }
                        }
                    }
                    catch { }
                }

                var dates = await GetSourceDatesAsync(fallbackPrep.BatchNo, "URETIM", null);
                var responseDto = new LabelDto.ProductLabelResponseDto
                {
                    Id = fallbackPrep.Id,
                    LotNo = fallbackPrep.BatchNo,
                    StockName = fallbackPrep.ProductName,
                    ParentLotNo = "URETIM",
                    Quantity = (double)fallbackPrep.TotalAmount,
                    CompanyName = "Kendi Üretim",
                    ExpiryDate = DateTime.Now.AddDays(7),
                    ProductionIngredients = ingredients,
                    DepoId = fallbackPrep.DepoId ?? 1,
                    AktifMi = true,
                    Barcod = fallbackPrep.BatchNo,
                    CreatedAt = fallbackPrep.CreatedAt,
                    ReceptionDate = dates.receptionDate,
                    SlaughterDate = dates.slaughterDate,
                    AnimalBreed = await GetSourceAnimalBreedAsync(fallbackPrep.BatchNo, "URETIM", null, fallbackPrep.ProductName),
                    KupeNo = await GetSourceKupeNoAsync(fallbackPrep.BatchNo, "URETIM")
                };
                await EnrichWithShipmentAsync(responseDto);
                return Ok(responseDto);
            }

            // 4. Fallback to Slaughter (Kesim)
            var kesim = await _context.Slaughters
                .FirstOrDefaultAsync(x => x.KupeNo == lotNo);

            if (kesim != null)
            {
                var dates = await GetSourceDatesAsync(kesim.KupeNo ?? $"SL-{kesim.Id}", kesim.ParentBatchNo, null);
                var responseDto = new LabelDto.ProductLabelResponseDto
                {
                    Id = kesim.Id,
                    LotNo = kesim.KupeNo ?? $"SL-{kesim.Id}",
                    StockName = kesim.UrunAdi ?? "Karkas Sığır/Kuzu",
                    ParentLotNo = kesim.ParentBatchNo,
                    Quantity = (kesim.Miktar ?? 0) > 0 ? (kesim.Miktar ?? 0) : kesim.KarkasAgirlik,
                    CompanyName = kesim.UreticiAdi ?? "Öz Üretim (Kesim)",
                    ExpiryDate = kesim.KesimTarihi.AddDays(7),
                    ProductionIngredients = new List<LabelDto.IngredientDetailDto>(),
                    DepoId = 1,
                    AktifMi = kesim.Status != "Sold",
                    Barcod = kesim.KupeNo,
                    CreatedAt = kesim.KesimTarihi,
                    ReceptionDate = dates.receptionDate ?? kesim.KesimTarihi,
                    SlaughterDate = kesim.KesimTarihi,
                    AnimalBreed = await GetSourceAnimalBreedAsync(kesim.KupeNo ?? $"SL-{kesim.Id}", kesim.ParentBatchNo, null, kesim.UrunAdi),
                    KupeNo = kesim.KupeNo
                };
                await EnrichWithShipmentAsync(responseDto);
                return Ok(responseDto);
            }

            // 6. Fallback to AnlikStok
            var stok = await _context.AnlikStoks
                .FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);

            if (stok != null)
            {
                var dates = await GetSourceDatesAsync(stok.LotNo, null, null);
                var responseDto = new LabelDto.ProductLabelResponseDto
                {
                    Id = stok.Id,
                    LotNo = stok.LotNo,
                    StockName = stok.StockName,
                    ParentLotNo = null,
                    Quantity = stok.Quantity,
                    CompanyName = stok.CompanyName ?? "Kendi Üretim",
                    ExpiryDate = stok.ExpiryDate ?? DateTime.Now.AddDays(7),
                    ProductionIngredients = new List<LabelDto.IngredientDetailDto>(),
                    DepoId = 1,
                    AktifMi = true,
                    Barcod = stok.Barcod,
                    CreatedAt = stok.CreatedAt ?? DateTime.Now,
                    ReceptionDate = dates.receptionDate,
                    SlaughterDate = dates.slaughterDate,
                    AnimalBreed = await GetSourceAnimalBreedAsync(stok.LotNo, null, null, stok.StockName),
                    KupeNo = await GetSourceKupeNoAsync(stok.LotNo, null)
                };
                await EnrichWithShipmentAsync(responseDto);
                return Ok(responseDto);
            }

            return NotFound("Lot bilgisi bulunamadı!");
        }

        private async Task<string> GetSourceAnimalBreedAsync(string lotNo, string? parentLotNo, int? goodsReceiptId, string stockName)
        {
            throw new NotImplementedException();
        }

        [HttpGet("api/LabelMvc/history/{lotNo}")]
        public async Task<IActionResult> GetHistory(string lotNo)
        {
            if (string.IsNullOrWhiteSpace(lotNo)) return BadRequest("LotNo boş");
            lotNo = lotNo.Trim();

            var label = await _context.ProductLabels
                .FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);

            var historyList = new List<object>();

            if (label != null)
            {
                var transfers = await _context.Transfers
                    .Where(x => x.ProductLabelId == label.Id)
                    .OrderByDescending(x => x.Tarih)
                    .ToListAsync();

                foreach (var t in transfers)
                {
                    historyList.Add(new
                    {
                        islem = t.Islem ?? "Transfer",
                        quantity = t.Quantity,
                        stockName = t.StockName ?? label.StockName,
                        depoAdi = t.DepoAdi ?? "Depo",
                        tarih = t.Tarih
                    });
                }
            }

            // Include Shipment records
            var shipments = await _context.Shipments
                .Where(x => x.BatchNo == lotNo || x.TraceabilityBarcode == lotNo)
                .ToListAsync();

            foreach (var s in shipments)
            {
                historyList.Add(new
                {
                    islem = "Çıkış",
                    quantity = (double)(s.Quantity ?? 0),
                    stockName = s.ProductName,
                    depoAdi = "Sevk: " + s.CustomerName,
                    tarih = s.Date
                });
            }

            // If no specific history found but product exists, provide an entry showing initial creation
            if (historyList.Count == 0 || (historyList.Count == shipments.Count && shipments.Count > 0))
            {
                string sName = "Ürün";
                double qty = 0;
                string dAdi = "Depo";
                DateTime dt = DateTime.Now;

                var fallbackLabel = label;
                var receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);
                var fallbackPrep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == lotNo);
                var kesim = await _context.Kesimler.FirstOrDefaultAsync(x => x.BatchNo == lotNo || x.Barcode == lotNo);
                var slaughter = await _context.SlaughterRecords.FirstOrDefaultAsync(x => x.BatchNo == lotNo || x.Barcode == lotNo);
                var slaughterDb = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == lotNo);

                if (fallbackLabel != null)
                {
                    sName = fallbackLabel.StockName ?? sName;
                    qty = fallbackLabel.Quantity;
                    var d = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == fallbackLabel.DepoId);
                    dAdi = d?.DepoAdi ?? $"Depo-{fallbackLabel.DepoId}";
                    dt = fallbackLabel.CreatedAt.HasValue ? fallbackLabel.CreatedAt.Value : DateTime.Now;
                }
                else if (receipt != null)
                {
                    sName = receipt.StockName ?? sName;
                    qty = receipt.Quantity;
                    dAdi = receipt.DepoAdi ?? dAdi;
                    dt = receipt.AcceptanceDate ?? receipt.CreatedAt ?? dt;
                }
                else if (fallbackPrep != null)
                {
                    sName = fallbackPrep.ProductName ?? sName;
                    qty = (double)fallbackPrep.TotalAmount;
                    dAdi = "Üretim Deposu";
                    dt = fallbackPrep.CreatedAt;
                }
                else if (slaughterDb != null)
                {
                    sName = slaughterDb.UrunAdi ?? "Karkas Sığır/Kuzu";
                    qty = (slaughterDb.Miktar ?? 0) > 0 ? (slaughterDb.Miktar ?? 0) : slaughterDb.KarkasAgirlik;
                    dAdi = "Soğuk Hava Deposu";
                    dt = slaughterDb.KesimTarihi;
                }
                else if (kesim != null)
                {
                    sName = kesim.ProductName ?? "Karkas Sığır/Kuzu";
                    qty = kesim.Quantity > 0 ? kesim.Quantity : kesim.KarkasAgirlik;
                    dAdi = "Soğuk Hava Deposu";
                    dt = kesim.SlaughterDate;
                }
                else if (slaughter != null)
                {
                    sName = slaughter.ProductName ?? "Karkas Sığır/Kuzu";
                    qty = slaughter.Quantity > 0 ? slaughter.Quantity : slaughter.KarkasAgirlik;
                    dAdi = "Soğuk Hava Deposu";
                    dt = slaughter.SlaughterDate;
                }

                historyList.Add(new
                {
                    islem = receipt != null ? "Giriş / Mal Kabul" : (fallbackPrep != null ? "Kendi Üretim" : "Giriş / Kesim"),
                    quantity = qty,
                    stockName = sName,
                    depoAdi = dAdi,
                    tarih = dt
                });
            }

            var orderedHistory = historyList
                .OrderByDescending(x => {
                    dynamic d = x;
                    return (DateTime)d.tarih;
                })
                .ToList();

            return Ok(orderedHistory);
        }

        [HttpPost("api/LabelMvc/process-label")]
        public async Task<IActionResult> ProcessLabel([FromBody] ProcessLabelDto dto)
        {
            if (dto == null || string.IsNullOrEmpty(dto.ParentLotNo))
            {
                return BadRequest("Geçersiz veri gönderildi.");
            }

            // Find parent label
            var parentLabel = await _context.ProductLabels
                .FirstOrDefaultAsync(x => x.LotNo == dto.ParentLotNo);

            // If not found in labels, construct one from GoodsReceipt or AnlikStok
            if (parentLabel == null)
            {
                var receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.LotNo == dto.ParentLotNo);
                if (receipt != null)
                {
                    parentLabel = new ProductLabel
                    {
                        LotNo = receipt.LotNo,
                        StockName = receipt.StockName,
                        Quantity = receipt.Quantity,
                        DepoId = 1,
                        CreatedAt = receipt.AcceptanceDate ?? DateTime.Now,
                        AktifMi = true,
                        Barcod = receipt.Barcod,
                        GoodsReceiptId = receipt.Id,
                        CompanyName = receipt.CompanyName,
                        ExpiryDate = receipt.ExpiryDate
                    };
                    _context.ProductLabels.Add(parentLabel);
                    await _context.SaveChangesAsync();
                }
                else
                {
                    var stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == dto.ParentLotNo);
                    if (stok != null)
                    {
                        parentLabel = new ProductLabel
                        {
                            LotNo = stok.LotNo,
                            StockName = stok.StockName,
                            Quantity = stok.Quantity,
                            DepoId = 1,
                            CreatedAt = stok.CreatedAt ?? DateTime.Now,
                            AktifMi = true,
                            Barcod = stok.Barcod,
                            CompanyName = stok.CompanyName,
                            ExpiryDate = stok.ExpiryDate
                        };
                        _context.ProductLabels.Add(parentLabel);
                        await _context.SaveChangesAsync();
                    }
                    else
                    {
                        var s = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == dto.ParentLotNo);
                        if (s != null)
                        {
                            parentLabel = new ProductLabel
                            {
                                LotNo = s.LotNo,
                                StockName = s.StockName,
                                Quantity = s.Quantity,
                                DepoId = 1,
                                CreatedAt = DateTime.Now,
                                AktifMi = true,
                                Barcod = s.Barcod,
                                CompanyName = s.CompanyName,
                                ExpiryDate = s.ExpiryDate
                            };
                            _context.ProductLabels.Add(parentLabel);
                            await _context.SaveChangesAsync();
                        }
                        else
                        {
                            Slaughter kesim = null;
                            if (dto.ParentLotNo != null && dto.ParentLotNo.StartsWith("SL-LOT-"))
                            {
                                if (int.TryParse(dto.ParentLotNo.Replace("SL-LOT-", ""), out int slaughterId))
                                {
                                    kesim = await _context.Slaughters.FirstOrDefaultAsync(x => x.Id == slaughterId);
                                }
                            }
                            if (kesim == null)
                            {
                                kesim = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == dto.ParentLotNo);
                            }

                            if (kesim != null)
                            {
                                parentLabel = new ProductLabel
                                {
                                    LotNo = string.IsNullOrWhiteSpace(kesim.KupeNo) ? $"SL-LOT-{kesim.Id}" : kesim.KupeNo,
                                    StockName = kesim.UrunAdi ?? "Karkas Sığır/Kuzu",
                                    Quantity = (kesim.Miktar ?? 0) > 0 ? (kesim.Miktar ?? 0) : kesim.KarkasAgirlik,
                                    DepoId = 1,
                                    CreatedAt = kesim.KesimTarihi,
                                    AktifMi = true,
                                    Barcod = kesim.KupeNo ?? $"SL-LOT-{kesim.Id}",
                                    CompanyName = kesim.UreticiAdi ?? "Öz Üretim (Kesim)",
                                    ExpiryDate = kesim.KesimTarihi.AddDays(7)
                                };
                                _context.ProductLabels.Add(parentLabel);
                                await _context.SaveChangesAsync();
                            }
                            else
                            {
                                var mKesim = await _context.Kesimler.FirstOrDefaultAsync(x => x.BatchNo == dto.ParentLotNo || x.Barcode == dto.ParentLotNo);
                                if (mKesim != null)
                                {
                                    parentLabel = new ProductLabel
                                    {
                                        LotNo = mKesim.BatchNo,
                                        StockName = mKesim.ProductName ?? "Karkas Sığır/Kuzu",
                                        Quantity = mKesim.Quantity > 0 ? mKesim.Quantity : mKesim.KarkasAgirlik,
                                        DepoId = 1,
                                        CreatedAt = mKesim.SlaughterDate,
                                        AktifMi = true,
                                        Barcod = mKesim.Barcode,
                                        CompanyName = mKesim.ProducerName ?? "Öz Üretim (Kesim)",
                                        ExpiryDate = mKesim.ExpiryDate
                                    };
                                    _context.ProductLabels.Add(parentLabel);
                                    await _context.SaveChangesAsync();
                                }
                                else
                                {
                                    return NotFound("Kaynak lot bulunamadı!");
                                }
                            }
                        }
                    }
                }
            }

            // Deduct from parent label
            parentLabel.Quantity -= dto.YeniMiktar;
            if (parentLabel.Quantity < 0) parentLabel.Quantity = 0;

            // Deduct from corresponding AnlikStok
            var parentStok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == dto.ParentLotNo)
                ?? await _context.AnlikStoks.FirstOrDefaultAsync(x => x.StockName != null && x.StockName.ToLower() == parentLabel.StockName.ToLower());
            if (parentStok != null)
            {
                parentStok.Quantity -= dto.YeniMiktar;
                if (parentStok.Quantity < 0) parentStok.Quantity = 0;
            }

            // Get target depo
            var targetDepo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == dto.HedefDepoId);
            string targetDepoAdi = targetDepo?.DepoAdi ?? "Bilinmeyen Depo";

            // Generate unique child/sub lot
            string childLotNo = !string.IsNullOrWhiteSpace(dto.ManuelLotNo)
                ? dto.ManuelLotNo.Trim()
                : $"{dto.ParentLotNo}-P{DateTime.Now:fff}";

            // Check if Lot No already exists
            var existingLabel = await _context.ProductLabels.AnyAsync(x => x.LotNo == childLotNo);
            if (existingLabel)
            {
                return BadRequest($"Bu Lot No ({childLotNo}) zaten kullanılmaktadır.");
            }

            // Find target Stock mapping to calculate ExpiryDate if group is MAMUL/YARIMAMUL
            var targetStockForExp = await _context.AnlikStoks
                .FirstOrDefaultAsync(s => s.StockName != null && s.StockName.ToLower() == dto.YeniUrunAdi.ToLower());

            DateTime? childExpiryDate = dto.ExpiryDate ?? parentLabel.ExpiryDate ?? DateTime.Now.AddDays(7);

            if (dto.ExpiryDate == null && targetStockForExp != null)
            {
                var normGrup = (targetStockForExp.GrupName ?? "").ToUpper()
                    .Replace("İ", "I").Replace("ı", "I")
                    .Replace("Ş", "S").Replace("Ğ", "G")
                    .Replace("Ü", "U").Replace("Ö", "O")
                    .Replace("Ç", "C").Trim();

                bool isMamulOrYarimamul = normGrup.Contains("MAMUL") || normGrup.Contains("YARI") || normGrup.Contains("YARIMAMUL");

                if (isMamulOrYarimamul)
                {
                    var normMuhafaza = (dto.MuhafazaDurumu ?? targetStockForExp.MuhafazaDurumu ?? "").ToUpper()
                        .Replace("İ", "I").Replace("ı", "I")
                        .Replace("Ş", "S").Replace("Ğ", "G")
                        .Replace("Ü", "U").Replace("Ö", "O")
                        .Replace("Ç", "C").Trim();

                    if (normMuhafaza.Contains("DONUK"))
                    {
                        childExpiryDate = DateTime.Now.AddMonths(6);
                    }
                    else if (normMuhafaza.Contains("TAZE"))
                    {
                        childExpiryDate = DateTime.Now.AddDays(7);
                    }
                }
            }

            // Create child Label
            var childLabel = new ProductLabel
            {
                LotNo = childLotNo,
                StockName = dto.YeniUrunAdi,
                Quantity = dto.YeniMiktar,
                DepoId = dto.HedefDepoId,
                CreatedAt = DateTime.Now,
                AktifMi = true,
                Barcod = childLotNo,
                ParentLotNo = dto.ParentLotNo,
                CompanyName = parentLabel.CompanyName ?? "Kendi Üretim",
                ExpiryDate = childExpiryDate,
                Sorumlu = dto.Sorumlu
            };
            _context.ProductLabels.Add(childLabel);
            await _context.SaveChangesAsync();

            // Create Transfers
            var childTransfer = new Transfer
            {
                ProductLabelId = childLabel.Id,
                DepoId = dto.HedefDepoId,
                Tarih = DateTime.Now,
                Islem = "Parçalama / Giriş",
                Quantity = dto.YeniMiktar,
                StockName = dto.YeniUrunAdi,
                DepoAdi = targetDepoAdi
            };
            _context.Transfers.Add(childTransfer);

            var parentTransfer = new Transfer
            {
                ProductLabelId = parentLabel.Id,
                DepoId = parentLabel.DepoId,
                Tarih = DateTime.Now,
                Islem = $"Parçalama (Yeni Lot: {childLotNo})",
                Quantity = -dto.YeniMiktar,
                StockName = parentLabel.StockName,
                DepoAdi = parentStok?.DepoAdi ?? "Kaynak Depo"
            };
            _context.Transfers.Add(parentTransfer);

            // Create child AnlikStok or consolidate if the product name already exists
            var existingStok = await _context.AnlikStoks
                .FirstOrDefaultAsync(x => x.StockName != null && x.StockName.ToLower() == dto.YeniUrunAdi.ToLower());

            if (existingStok != null)
            {
                existingStok.Quantity += dto.YeniMiktar;
                existingStok.ExpiryDate = childExpiryDate;
                if (!string.IsNullOrEmpty(dto.MuhafazaDurumu))
                {
                    existingStok.MuhafazaDurumu = dto.MuhafazaDurumu;
                }
            }
            else
            {
                var childStok = new AnlikStok
                {
                    StockName = dto.YeniUrunAdi,
                    StockKodu = "P001",
                    Barcod = childLotNo,
                    LotNo = childLotNo,
                    Quantity = dto.YeniMiktar,
                    DepoAdi = targetDepoAdi,
                    GrupName = targetStockForExp?.GrupName ?? "Mamul",
                    CreatedAt = DateTime.Now,
                    CompanyName = parentLabel.CompanyName ?? "Kendi Üretim",
                    ExpiryDate = childExpiryDate,
                    MuhafazaDurumu = dto.MuhafazaDurumu ?? targetStockForExp?.MuhafazaDurumu
                };
                _context.AnlikStoks.Add(childStok);
            }

            await _context.SaveChangesAsync();

            return Ok(new { success = true, lotNo = childLotNo });
        }

        [HttpGet("api/DepoMvc")]
        public async Task<IActionResult> GetDepos()
        {
            var list = await _context.Depos.ToListAsync();
            return Ok(list);
        }

        [HttpPost("api/Label/create-shipment")]
        public async Task<IActionResult> CreateShipmentFromLabel([FromBody] CreateShipmentFromLabelDto dto)
        {
            if (dto == null || string.IsNullOrEmpty(dto.LotNo))
            {
                return BadRequest("Geçersiz veri gönderildi.");
            }

            // 1. Deduct from source according to SourceType
            if (dto.SourceType == "Etiket")
            {
                var label = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == dto.LotNo);
                if (label != null)
                {
                    label.Quantity -= (double)dto.Quantity;
                    if (label.Quantity < 0) label.Quantity = 0;
                }

                var stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == dto.LotNo)
                    ?? await _context.AnlikStoks.FirstOrDefaultAsync(x => x.StockName != null && x.StockName.ToLower() == dto.ProductName.ToLower());
                if (stok != null)
                {
                    stok.Quantity -= (double)dto.Quantity;
                    if (stok.Quantity < 0) stok.Quantity = 0;
                }
            }
            else if (dto.SourceType == "Mal Kabul")
            {
                var receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.LotNo == dto.LotNo);
                if (receipt != null)
                {
                    receipt.Quantity -= (double)dto.Quantity;
                    if (receipt.Quantity < 0) receipt.Quantity = 0;
                }
            }
            else if (dto.SourceType == "Kesim" || dto.SourceType == "Slaughter")
            {
                var kesim = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == dto.LotNo);
                if (kesim != null)
                {
                    if (kesim.Miktar > 0)
                    {
                        kesim.Miktar -= (double)dto.Quantity;
                        if (kesim.Miktar < 0) kesim.Miktar = 0;
                    }
                    else
                    {
                        kesim.KarkasAgirlik -= (double)dto.Quantity;
                        if (kesim.KarkasAgirlik < 0) kesim.KarkasAgirlik = 0;
                    }
                }
            }
            else if (dto.SourceType == "Üretim")
            {
                var prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == dto.LotNo);
                if (prep != null)
                {
                    prep.TotalAmount -= dto.Quantity;
                    if (prep.TotalAmount < 0) prep.TotalAmount = 0;
                }
            }
            else if (dto.SourceType == "Anlık Stok")
            {
                var stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == dto.LotNo)
                    ?? await _context.AnlikStoks.FirstOrDefaultAsync(x => x.StockName != null && x.StockName.ToLower() == dto.ProductName.ToLower());
                if (stok != null)
                {
                    stok.Quantity -= (double)dto.Quantity;
                    if (stok.Quantity < 0) stok.Quantity = 0;
                }
            }

            // Also update Stocks table
            var stockGlobal = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.StockName == dto.ProductName && x.LotNo == dto.LotNo);
            if (stockGlobal != null)
            {
                stockGlobal.Quantity -= (double)dto.Quantity;
                if (stockGlobal.Quantity < 0) stockGlobal.Quantity = 0;
            }

            // 2. Add shipment record
            var shipment = new ShipmentControl
            {
                Date = dto.Date,
                CustomerName = dto.CustomerName,
                ProductName = dto.ProductName,
                PreservationType = dto.PreservationType ?? "SOĞUK",
                BatchNo = dto.LotNo,
                ProductTemp = (double?)dto.ProductTemp,
                VehicleTemp = (double?)dto.VehicleTemp,
                GeneralStatus = "UYGUN",
                NumberPlate = dto.NumberPlate,
                DriverName = dto.DriverName,
                ExpiryDate = dto.ExpiryDate,
                TraceabilityBarcode = dto.LotNo,
                ApprovedBy = "Sistem",
                PreparedBy = "Sistem",
                Quantity = dto.Quantity
            };

            _context.Shipments.Add(shipment);
            await _context.SaveChangesAsync();

            return Ok(new { success = true });
        }
    }

    public class CreateShipmentFromLabelDto
    {
        public string LotNo { get; set; }
        public string ProductName { get; set; }
        public decimal Quantity { get; set; }
        public string CustomerName { get; set; }
        public DateTime Date { get; set; }
        public DateTime ExpiryDate { get; set; }
        public string DriverName { get; set; }
        public string NumberPlate { get; set; }
        public decimal? ProductTemp { get; set; }
        public decimal? VehicleTemp { get; set; }
        public string PreservationType { get; set; }
        public string SourceType { get; set; }
    }

    public class ProcessLabelDto
    {
        public string ParentLotNo { get; set; }
        public string YeniUrunAdi { get; set; }
        public double YeniMiktar { get; set; }
        public int HedefDepoId { get; set; }
        public string? ManuelLotNo { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public string? MuhafazaDurumu { get; set; }
        public string? Sorumlu { get; set; }
        public double? Sicaklik { get; set; }
    }

    public class CreateManualLabelRequest
    {
        public string StockName { get; set; }
        public double Quantity { get; set; }
        public int DepoId { get; set; }
        public int GoodsReceiptId { get; set; }
        public string LotNo { get; set; }
        public string CompanyName { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public DateTime? CreatedAt { get; set; }
        public string? Icindekiler { get; set; }
        public string? AlerjenBilgisi { get; set; }
    }
}














