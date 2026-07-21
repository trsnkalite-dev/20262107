using AnteMortemAPİ.Context;
using AnteMortemAPİ.Dto.LabelDtos;
using AnteMortemAPİ.Entitity;
using AnteMortemWeb.UI.Context;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static AnteMortemAPİ.Dto.LabelDtos.LabelDto;

namespace AnteMortemWeb.UI.Controllers.Api
{
    [ApiController]

    public class LabelApiController : ControllerBase
    {
        private readonly Apicontext _context;


        public LabelApiController(Apicontext context)
        {
            _context = context;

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

        private async Task<string> GetSourceAnimalBreedAsync(string lotNo, string? parentLotNo, int? goodsReceiptId, string? stockName)
        {
            var ksm = await _context.Kesimler.FirstOrDefaultAsync(x => x.BatchNo == lotNo || x.Barcode == lotNo || (!string.IsNullOrEmpty(parentLotNo) && (x.BatchNo == parentLotNo || x.Barcode == parentLotNo)));
            if (ksm != null && !string.IsNullOrEmpty(ksm.AnimalBreed))
            {
                return ksm.AnimalBreed;
            }

            var slRec = await _context.SlaughterRecords.FirstOrDefaultAsync(x => x.BatchNo == lotNo || x.Barcode == lotNo || (!string.IsNullOrEmpty(parentLotNo) && (x.BatchNo == parentLotNo || x.Barcode == parentLotNo)));
            if (slRec != null && !string.IsNullOrEmpty(slRec.AnimalBreed))
            {
                return slRec.AnimalBreed;
            }

            var slDb = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == lotNo || x.ParentBatchNo == lotNo || (!string.IsNullOrEmpty(parentLotNo) && (x.KupeNo == parentLotNo || x.ParentBatchNo == parentLotNo)));
            if (slDb != null && !string.IsNullOrEmpty(slDb.HayvanCinsi))
            {
                return slDb.HayvanCinsi;
            }

            if (!string.IsNullOrEmpty(stockName))
            {
                var nameUpper = stockName.ToUpperInvariant();
                if (nameUpper.Contains("KUZU") || nameUpper.Contains("KOYUN")) return "Kuzu";
                if (nameUpper.Contains("DANA") || nameUpper.Contains("SIĞIR") || nameUpper.Contains("DÜVE")) return "Dana";
            }

            return "Dana";
        }

        private async Task<string?> GetSourceKupeNoAsync(string lotNo, string? parentLotNo)
        {
            if (string.IsNullOrWhiteSpace(lotNo))
                return null;

            string[] parentLots = !string.IsNullOrWhiteSpace(parentLotNo)
                ? parentLotNo.Split(',').Select(x => x.Trim()).ToArray()
                : Array.Empty<string>();

            // 1- Önce doğrudan Slaughter tablosunda ara
            var slaughter = await _context.Slaughters
                .FirstOrDefaultAsync(x =>
                    x.KupeNo == lotNo ||
                    x.ParentBatchNo == lotNo ||
                    parentLots.Contains(x.KupeNo) ||
                    parentLots.Contains(x.ParentBatchNo));

            if (slaughter != null)
                return slaughter.KupeNo;

            // 2- Kesim tablosunda ara
            var kesim = await _context.Kesimler
                .FirstOrDefaultAsync(x =>
                    x.BatchNo == lotNo ||
                    x.Barcode == lotNo ||
                    parentLots.Contains(x.BatchNo) ||
                    parentLots.Contains(x.Barcode));

            if (kesim != null)
            {
                if (!string.IsNullOrWhiteSpace(kesim.ParentBatchNo))
                {
                    var sl = await _context.Slaughters
                        .FirstOrDefaultAsync(x =>
                            x.KupeNo == kesim.ParentBatchNo ||
                            x.ParentBatchNo == kesim.ParentBatchNo);

                    if (sl != null)
                        return sl.KupeNo;

                    return kesim.ParentBatchNo;
                }

                if (!string.IsNullOrWhiteSpace(kesim.BatchNo))
                    return kesim.BatchNo;
            }

            // 3- ProductLabel üzerinden üst lotu takip et
            var label = await _context.ProductLabels
                .FirstOrDefaultAsync(x => x.LotNo == lotNo);

            if (label != null && !string.IsNullOrWhiteSpace(label.ParentLotNo))
            {
                return await GetSourceKupeNoAsync(label.ParentLotNo, null);
            }

            // 4- Üretim lotunu takip et
            var prep = await _context.ProductPreparations
                .FirstOrDefaultAsync(x => x.BatchNo == lotNo);

            if (prep != null)
            {
                return await GetSourceKupeNoAsync(prep.BatchNo, "URETIM");
            }

            // Küpe bulunamadı
            return null;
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

        [HttpGet("api/Label/barcode/{lotNo}")]
        public async Task<IActionResult> GetBarcode(string lotNo)
        {
            Console.WriteLine($"DEBUG: GetBarcode called with: {lotNo}");
            if (string.IsNullOrWhiteSpace(lotNo)) return BadRequest("LotNo boş");
            // Handle multiple comma-separated lot numbers by taking the first one
            lotNo = lotNo.Split(',')[0].Trim();

            var label = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);
            Console.WriteLine($"DEBUG: Label found: {label != null}");
            if (label != null)
            {
                var prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == lotNo);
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
                    DepoId = label.DepoId,
                    AktifMi = label.AktifMi,
                    Barcod = label.Barcod,
                    CreatedAt = label.CreatedAt,
                    ReceptionDate = dates.receptionDate,
                    SlaughterDate = dates.slaughterDate,
                    AnimalBreed = await GetSourceAnimalBreedAsync(label.LotNo, label.ParentLotNo, label.GoodsReceiptId, label.StockName),
                    KupeNo = await GetSourceKupeNoAsync(label.LotNo, label.ParentLotNo),
                    Sorumlu = label.Sorumlu ?? prep?.Sorumlu,
                    MuhafazaDurumu = label.MuhafazaDurumu ?? prep?.MuhafazaDurumu,
                    Sicaklik = label.Sicaklik,
                    ProductionIngredients = prep?.IngredientsData != null ? Newtonsoft.Json.JsonConvert.DeserializeObject<List<LabelDto.IngredientDetailDto>>(prep.IngredientsData) : null
                };

                // 1. Existing Label Temp
                responseDto.Sicaklik = label.Sicaklik;

                // 2. Temp Control lookup
                if (responseDto.Sicaklik == null)
                {
                    var tempKontrol = await _context.UrunSicaklikKontrolleri
                        .OrderByDescending(x => x.Id)
                        .FirstOrDefaultAsync(x => x.PartiNo == label.LotNo || (label.ParentLotNo != null && x.PartiNo == label.ParentLotNo));
                    responseDto.Sicaklik = tempKontrol?.OlculenSicaklik;
                }

                // 3. Enrich with Shipment (which might add more shipment data)
                await EnrichWithShipmentAsync(responseDto);

                // 4. If still null, check shipment temp
                if (responseDto.Sicaklik == null && responseDto.HasShipment && responseDto.ShipmentId.HasValue)
                {
                    var shipment = await _context.Shipments.FindAsync(responseDto.ShipmentId.Value);
                    if (shipment?.ProductTemp.HasValue == true)
                    {
                        responseDto.Sicaklik = (double)shipment.ProductTemp.Value;
                    }
                }

                // 5. Apply defaults
                if (responseDto.Sicaklik == null)
                {
                    var muhafaza = (responseDto.MuhafazaDurumu ?? "").Trim().ToUpperInvariant();
                    if (muhafaza == "DONUK") responseDto.Sicaklik = -10;
                    else if (muhafaza == "TAZE") responseDto.Sicaklik = 4;
                }

                return Ok(responseDto);
            }

            // 2. Fallback to GoodsReceipt
            var receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);
            if (receipt != null)
            {
                var dList = await _context.Depos.ToListAsync();
                var resolvedDepoId = receipt.DepoId ?? dList.FirstOrDefault(d => d.DepoAdi == receipt.DepoAdi)?.DepoId ?? 1;
                var dates = await GetSourceDatesAsync(receipt.LotNo, null, receipt.Id);
                var responseDto = new LabelDto.ProductLabelResponseDto
                {
                    Id = receipt.Id,
                    LotNo = receipt.LotNo,
                    StockName = receipt.StockName,
                    Quantity = receipt.Quantity,
                    CompanyName = receipt.CompanyName ?? "Dış Tedarikçi",
                    ExpiryDate = receipt.ExpiryDate ?? DateTime.Now.AddDays(7),
                    DepoId = resolvedDepoId,
                    AktifMi = true,
                    Barcod = receipt.Barcod,
                    CreatedAt = receipt.AcceptanceDate ?? receipt.CreatedAt ?? DateTime.Now,
                    ReceptionDate = receipt.AcceptanceDate ?? dates.receptionDate,
                    SlaughterDate = dates.slaughterDate,
                    AnimalBreed = await GetSourceAnimalBreedAsync(receipt.LotNo, null, receipt.Id, receipt.StockName),
                    KupeNo = await GetSourceKupeNoAsync(receipt.LotNo, null),
                    MuhafazaDurumu = receipt.MuhafazaDurumu,
                    Sorumlu = receipt.ReceivedBy
                };
                await EnrichWithShipmentAsync(responseDto);
                return Ok(responseDto);
            }

            // 3. Fallback to ProductPreparation
            var fallbackPrep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == lotNo);
            if (fallbackPrep != null)
            {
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
                    DepoId = fallbackPrep.DepoId ?? 1,
                    AktifMi = true,
                    Barcod = fallbackPrep.BatchNo,
                    CreatedAt = fallbackPrep.CreatedAt,
                    ReceptionDate = dates.receptionDate,
                    SlaughterDate = dates.slaughterDate,
                    AnimalBreed = await GetSourceAnimalBreedAsync(fallbackPrep.BatchNo, "URETIM", null, fallbackPrep.ProductName),
                    KupeNo = await GetSourceKupeNoAsync(fallbackPrep.BatchNo, "URETIM"),
                    Sorumlu = fallbackPrep.Sorumlu,
                    MuhafazaDurumu = fallbackPrep.MuhafazaDurumu
                };
                await EnrichWithShipmentAsync(responseDto);
                return Ok(responseDto);
            }

            // 4. Fallback to Slaughter/Kesim
            var slaughter = await _context.Slaughters.FirstOrDefaultAsync(x => x.KupeNo == lotNo || x.ParentBatchNo == lotNo);
            if (slaughter != null)
            {
                var dList = await _context.Depos.ToListAsync();
                var resolvedDepoId = dList.FirstOrDefault(d => d.DepoAdi == "Kesim Deposu")?.DepoId ?? 1;
                var dates = await GetSourceDatesAsync(slaughter.KupeNo ?? $"SL-{slaughter.Id}", slaughter.ParentBatchNo, null);
                var responseDto = new LabelDto.ProductLabelResponseDto
                {
                    Id = slaughter.Id,
                    LotNo = slaughter.KupeNo ?? $"SL-{slaughter.Id}",
                    StockName = slaughter.UrunAdi ?? "Karkas Sığır/Kuzu",
                    ParentLotNo = slaughter.ParentBatchNo,
                    Quantity = (slaughter.Miktar ?? 0) > 0 ? (slaughter.Miktar ?? 0) : slaughter.KarkasAgirlik,
                    CompanyName = slaughter.UreticiAdi ?? "Öz Üretim (Kesim)",
                    ExpiryDate = slaughter.KesimTarihi.AddDays(7),
                    DepoId = resolvedDepoId,
                    AktifMi = slaughter.Status != "Sold",
                    Barcod = slaughter.KupeNo ?? $"SL-{slaughter.Id}",
                    CreatedAt = slaughter.KesimTarihi,
                    ReceptionDate = dates.receptionDate ?? slaughter.KesimTarihi,
                    SlaughterDate = slaughter.KesimTarihi,
                    AnimalBreed = await GetSourceAnimalBreedAsync(slaughter.KupeNo ?? $"SL-{slaughter.Id}", slaughter.ParentBatchNo, null, slaughter.UrunAdi),
                    KupeNo = slaughter.KupeNo
                };
                await EnrichWithShipmentAsync(responseDto);
                return Ok(responseDto);
            }

            // 4.5. Handle "URETIM" as a fallback
            if (lotNo == "URETIM")
            {
                return Ok(new LabelDto.ProductLabelResponseDto
                {
                    LotNo = "URETIM",
                    StockName = "Üretim",
                    Quantity = 0,
                    CompanyName = "Kendi Üretim",
                    AktifMi = true,
                    Barcod = "URETIM",
                    CreatedAt = DateTime.Now
                });
            }

            // 5. Fallback to AnlikStok
            var stok = await _context.AnlikStoks.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);
            if (stok != null)
            {
                var dList = await _context.Depos.ToListAsync();
                var resolvedDepoId = dList.FirstOrDefault(d => d.DepoAdi == stok.DepoAdi)?.DepoId ?? 1;
                var dates = await GetSourceDatesAsync(stok.LotNo, null, null);
                var responseDto = new LabelDto.ProductLabelResponseDto
                {
                    Id = stok.Id,
                    LotNo = stok.LotNo,
                    StockName = stok.StockName,
                    Quantity = stok.Quantity,
                    CompanyName = stok.CompanyName ?? "Kendi Üretim",
                    ExpiryDate = stok.ExpiryDate ?? DateTime.Now.AddDays(7),
                    DepoId = resolvedDepoId,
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

        [HttpGet("api/Label/active-lots")]
        public async Task<IActionResult> GetActiveLots(string? filter = null)
        {
            var query = _context.ProductLabels
                .Where(x => x.AktifMi);

            if (!string.IsNullOrEmpty(filter))
            {
                query = query.Where(x => x.LotNo.Contains(filter) || x.StockName.Contains(filter));
            }

            var activeLots = await query
     .Select(x => new
     {
         lotNo = x.LotNo,
         stockName = x.StockName,
         isActive = x.Quantity > 0,
         animalBreed = ""
     })
     .Distinct()
     .ToListAsync();

            var stokQuery = _context.AnlikStoks.AsQueryable();
            if (!string.IsNullOrEmpty(filter))
            {
                stokQuery = stokQuery.Where(x => x.LotNo.Contains(filter) || x.StockName.Contains(filter));
            }

            var anlikStokLots = await stokQuery
      .Select(x => new
      {
          lotNo = x.LotNo,
          stockName = x.StockName,
          isActive = x.Quantity > 0,
          animalBreed = ""
      })
      .Distinct()
      .ToListAsync();

            var combined = activeLots.Concat(anlikStokLots)
                .GroupBy(x => x.lotNo)
                .Select(g => g.OrderByDescending(x => x.isActive).First())
                .ToList();

            var result = new List<object>();
            var lotNos = combined
    .Select(x => x.lotNo)
    .Distinct()
    .ToList();

            var slaughterDict = await _context.Slaughters
                .Where(x => lotNos.Contains(x.KupeNo))
                .ToDictionaryAsync(x => x.KupeNo);
            foreach (var item in combined)
            {
                string breed = "";

                if (slaughterDict.TryGetValue(item.lotNo, out var slaughter))
                {
                    breed = slaughter.HayvanCinsi ?? "";
                }

                result.Add(new
                {
                    item.lotNo,
                    item.stockName,
                    item.isActive,
                    animalBreed = breed
                });
            }

            return Ok(result);
        }



        [HttpPost("api/Label/process-label")]
        public async Task<IActionResult> ProcessLabel([FromBody] ProcessLabelDto dto)
        {
            try
            {
                Console.WriteLine($"ProcessLabel received. Items count: {dto.Items?.Count}");
                if (dto.Items != null)
                {
                    foreach (var item in dto.Items)
                    {
                        Console.WriteLine($"Item LotNo: {item.LotNo}, ProductName: {item.ProductName}, Quantity: {item.Quantity}");
                    }
                }

                var parentLotNos = dto.ParentLotNos ?? new List<string>();
                if (!string.IsNullOrWhiteSpace(dto.ParentLotNo)) parentLotNos.Add(dto.ParentLotNo);
                parentLotNos = parentLotNos.Distinct().Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                if (parentLotNos.Count == 0) return BadRequest("Kaynak lot bilgisi bulunamadı.");

                var targetDepo = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == dto.HedefDepoId);
                if (targetDepo == null) return BadRequest("Hedef depo bulunamadı.");

                var parentLabels = new List<ProductLabel>();
                foreach (var lotNo in parentLotNos)
                {
                    Console.WriteLine($"Searching for parent lot: {lotNo}");
                    var cleanLot = lotNo.Trim().ToLower();

                    // Önce ProductLabel'da ara
                    var pLabel = await _context.ProductLabels
                        .FirstOrDefaultAsync(x => x.LotNo != null && x.LotNo.Trim().ToLower() == cleanLot);

                    if (pLabel != null)
                    {
                        Console.WriteLine($"Found in ProductLabels: {pLabel.LotNo}");
                        parentLabels.Add(pLabel);
                        continue;
                    }

                    // Sonra ProductPreparation'da ara ve varsa etiket oluştur
                    var prep = await _context.ProductPreparations
                        .FirstOrDefaultAsync(x => x.BatchNo != null && x.BatchNo.Trim().ToLower() == cleanLot);

                    if (prep != null)
                    {
                        var existingLabel = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == prep.BatchNo);
                        if (existingLabel != null)
                        {
                            Console.WriteLine($"Found existing label in ProductLabels for prep: {prep.BatchNo}");
                            parentLabels.Add(existingLabel);
                            continue;
                        }

                        var newLabel = new ProductLabel
                        {
                            LotNo = prep.BatchNo,
                            StockName = prep.ProductName,
                            Quantity = (double)prep.TotalAmount,
                            DepoId = prep.DepoId ?? targetDepo.DepoId,
                            CreatedAt = prep.CreatedAt,
                            AktifMi = true,
                            CompanyName = "Kendi Üretim",
                            Sorumlu = prep.Sorumlu,
                            MuhafazaDurumu = prep.MuhafazaDurumu
                        };
                        _context.ProductLabels.Add(newLabel);
                        await _context.SaveChangesAsync();
                        parentLabels.Add(newLabel);
                        continue;
                    }

                    // En son AnlikStok'ta ara
                    var anlikStok = await _context.AnlikStoks
                        .FirstOrDefaultAsync(x => (x.LotNo != null && x.LotNo.Trim().ToLower() == cleanLot) || (x.Barcod != null && x.Barcod.Trim().ToLower() == cleanLot));

                    if (anlikStok != null)
                    {
                        Console.WriteLine($"Found in AnlikStoks: {anlikStok.LotNo}");
                        var newLabel = new ProductLabel
                        {
                            LotNo = anlikStok.LotNo ?? anlikStok.Barcod ?? lotNo,
                            StockName = anlikStok.StockName ?? "Bilinmeyen Ürün",
                            Quantity = anlikStok.Quantity,
                            DepoId = targetDepo.DepoId,
                            CreatedAt = anlikStok.CreatedAt ?? DateTime.Now,
                            AktifMi = true,
                            CompanyName = anlikStok.CompanyName ?? "Öz Üretim",
                            MuhafazaDurumu = anlikStok.MuhafazaDurumu,

                        };
                        _context.ProductLabels.Add(newLabel);
                        await _context.SaveChangesAsync();
                        parentLabels.Add(newLabel);
                    }
                    else
                    {
                        Console.WriteLine($"Not found in ProductLabels, ProductPreparations, or AnlikStoks: {lotNo}");
                    }
                }

                if (parentLabels.Count == 0) return NotFound("Hiçbir kaynak lot bulunamadı.");

                List<ProcessLabelItemDto> itemsToProcess = new List<ProcessLabelItemDto>();
                if (dto.Items != null && dto.Items.Count > 0)
                {
                    itemsToProcess = dto.Items;
                }
                else
                {
                    itemsToProcess.Add(new ProcessLabelItemDto
                    {
                        LotNo = dto.ManuelLotNo,
                        ProductName = dto.YeniUrunAdi,
                        Quantity = dto.YeniMiktar,
                        Sorumlu = dto.Sorumlu
                    });
                }

                foreach (var item in itemsToProcess)
                {
                    var childLotNo = !string.IsNullOrWhiteSpace(item.LotNo) ? item.LotNo.Trim() : $"{parentLotNos.First()}-P{DateTime.Now:fff}";

                    var muhafazaDurumu = !string.IsNullOrWhiteSpace(dto.MuhafazaDurumu) ? dto.MuhafazaDurumu : parentLabels.FirstOrDefault()?.MuhafazaDurumu;
                    var expiryDate = ((muhafazaDurumu?.Trim().ToUpper() == "DONUK") ? DateTime.Now.AddMonths(6) : DateTime.Now.AddDays(7));

                    var childLabel = new ProductLabel
                    {
                        LotNo = childLotNo,
                        StockName = !string.IsNullOrWhiteSpace(item.ProductName) ? item.ProductName : (parentLabels.FirstOrDefault()?.StockName ?? "Bilinmeyen Ürün"),
                        Quantity = item.Quantity,
                        DepoId = targetDepo.DepoId,
                        CreatedAt = DateTime.Now,
                        AktifMi = true,
                        Barcod = childLotNo,
                        ParentLotNo = string.Join(",", parentLotNos), // Still keep for compatibility
                        CompanyName = "TARSAN",
                        ExpiryDate = expiryDate,
                        Sorumlu = !string.IsNullOrWhiteSpace(item.Sorumlu) ? item.Sorumlu : (dto.Sorumlu ?? parentLabels.FirstOrDefault()?.Sorumlu),
                        MuhafazaDurumu = muhafazaDurumu,
                        Sicaklik = item.Sicaklik ?? dto.Sicaklik
                    };
                    _context.ProductLabels.Add(childLabel);
                    await _context.SaveChangesAsync(); // Need Id

                    // Add Traceability Lineage records
                    foreach (var parentLot in parentLotNos)
                    {
                        var lineage = new TraceabilityLineage
                        {
                            ParentLotNo = parentLot,
                            ChildLotNo = childLotNo,
                            OperationType = "Parçalama",
                            CreatedAt = DateTime.Now
                        };
                        _context.TraceabilityLineages.Add(lineage);
                    }
                }

                double remainingToDeduct = itemsToProcess.Sum(i => i.Quantity);
                Console.WriteLine($"Total requested deduction: {remainingToDeduct}");
                foreach (var p in parentLabels)
                {
                    if (remainingToDeduct <= 0) break;

                    double take = Math.Min(p.Quantity, remainingToDeduct);

                    Console.WriteLine($"Processing Parent Lot: {p.LotNo}, Current Qty: {p.Quantity}, Deducting: {take}");
                    Console.WriteLine($"Parent Label Details: LotNo={p.LotNo}, GoodsReceiptId={p.GoodsReceiptId}, ParentLotNo={p.ParentLotNo}");

                    p.Quantity -= take;
                    Console.WriteLine($"Updated Parent Lot: {p.LotNo}, New Qty: {p.Quantity}");

                    remainingToDeduct -= take;

                    if (p.Quantity <= 0.01)
                    {
                        p.Quantity = 0;
                        p.AktifMi = false;
                    }

                    // Linked entities update - consolidate AnlikStok update
                    var pLotNoTrimmed = p.LotNo?.Trim().ToLower();
                    var pBarcodTrimmed = p.Barcod?.Trim().ToLower();

                    var linkedStok = await _context.AnlikStoks.FirstOrDefaultAsync(x =>
                        (x.LotNo != null && x.LotNo.Trim().ToLower() == pLotNoTrimmed) ||
                        (x.Barcod != null && x.Barcod.Trim().ToLower() == pBarcodTrimmed)
                    );

                    if (linkedStok != null)
                    {
                        linkedStok.Quantity = p.Quantity;
                        if (linkedStok.Quantity <= 0.01)
                        {
                            _context.AnlikStoks.Remove(linkedStok);
                        }
                        Console.WriteLine($"AnlikStok {linkedStok.LotNo} quantity updated to: {linkedStok.Quantity}");
                    }

                    // Update Slaughter record if exists
                    Console.WriteLine($"Looking for slaughter record for Lot: {p.LotNo}, Trimmed: {pLotNoTrimmed}");
                    var slaughterRecord = await _context.Slaughters.FirstOrDefaultAsync(x =>
                        (x.KupeNo != null && x.KupeNo.Trim().ToLower() == pLotNoTrimmed) ||
                        (x.ParentBatchNo != null && x.ParentBatchNo.Trim().ToLower() == pLotNoTrimmed)
                    );
                    if (slaughterRecord != null)
                    {
                        Console.WriteLine($"Found Slaughter record: {slaughterRecord.KupeNo}, ParentBatchNo: {slaughterRecord.ParentBatchNo}. Current Miktar: {slaughterRecord.Miktar}");
                        slaughterRecord.Miktar = p.Quantity;

                        // Label Index KarkasAgirlik'i kullanıyorsa onu da güncelle
                        slaughterRecord.KarkasAgirlik = (double)p.Quantity;

                        if (slaughterRecord.Miktar <= 0.01)
                        {
                            slaughterRecord.Miktar = 0;
                            slaughterRecord.KarkasAgirlik = 0;
                            slaughterRecord.Status = "Sold";
                        }
                        Console.WriteLine($"Slaughter {slaughterRecord.KupeNo} quantity updated to: {slaughterRecord.Miktar}");
                    }
                    else
                    {
                        // Log all slaughter records for debugging purposes if needed - careful about performance
                        Console.WriteLine($"Slaughter record NOT found for Lot: {p.LotNo}, pLotNoTrimmed: {pLotNoTrimmed}. Searching Slaughters table for this lot.");
                    }

                    var prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == p.LotNo);
                    if (prep != null)
                    {
                        prep.TotalAmount = (decimal)p.Quantity;
                        Console.WriteLine($"ProductPreparation {prep.BatchNo} quantity updated to: {prep.TotalAmount}");
                    }
                }

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException ex)
                {
                    Console.WriteLine($"DB Update Exception: {ex.Message}");
                    if (ex.InnerException != null) Console.WriteLine($"Inner Exception: {ex.InnerException.Message}");
                    throw;
                }

                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"General Exception: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }




        [HttpGet("api/Label/warehouse-temperatures/{lotNo}")]
        public async Task<IActionResult> GetWarehouseTemperatures(string lotNo)
        {
            // 1. Locate the product label or corresponding entity to find the storage location
            var label = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);

            // 2. Identify the warehouse (Depo)
            var allDepos = await _context.Depos.ToListAsync();
            AnteMortemAPİ.Entitity.Depo? matchingDepo = null;

            if (label != null)
            {
                matchingDepo = allDepos.FirstOrDefault(d => d.DepoId == label.DepoId);
            }
            else
            {
                // If label not found, try other lookups like slaughter/goodsreceipt if necessary
                // For now, focus on the primary case
            }

            if (matchingDepo != null)
            {
                var targetDate = DateTime.Today; // Assuming current date for now, as it's for the dashboard
                var tempLogs = await _context.DepoSicakliks
                    .Where(x => x.DepoId == matchingDepo.DepoId && x.Tarih.Date == targetDate.Date)
                    .OrderBy(x => x.Saat)
                    .ToListAsync();

                return Ok(new
                {
                    HasLogs = tempLogs.Any(),
                    Logs = tempLogs.Select(l => new
                    {
                        Saat = l.Saat,
                        Sicaklik = l.Sicaklik,
                        Nem = l.Nem,
                        Aciklama = l.Aciklama
                    }),
                    DepoAdi = matchingDepo.DepoAdi,
                    DepoId = matchingDepo.DepoId,
                    TargetDate = targetDate
                });
            }

            return Ok(new { HasLogs = false, Logs = new List<object>(), DepoAdi = "Bilinmeyen Depo", DepoId = 0, TargetDate = DateTime.Today });
        }




        [HttpGet("api/Label/history/{lotNo}")]
        public async Task<IActionResult> GetHistory(string lotNo)
        {
            if (string.IsNullOrWhiteSpace(lotNo)) return BadRequest("LotNo boş");
            lotNo = lotNo.Trim();

            var label = await _context.ProductLabels
                .FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo);

            var tempKontrol = await _context.UrunSicaklikKontrolleri.FirstOrDefaultAsync(x => x.PartiNo == lotNo);
            double? sicaklikFromKontrol = tempKontrol?.OlculenSicaklik;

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
                        tarih = t.Tarih,
                        sorumlu = label.Sorumlu,
                        sicaklik = label.Sicaklik ?? sicaklikFromKontrol
                    });
                }
            }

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
                    tarih = s.Date,
                    sorumlu = s.Sorumlu,
                    sicaklik = s.ProductTemp ?? sicaklikFromKontrol
                });
            }

            var stockTransfers = await _context.StockTransfers
                .Where(x => x.LotNo == lotNo)
                .ToListAsync();

            foreach (var t in stockTransfers)
            {
                historyList.Add(new
                {
                    islem = "Depo Transferi",
                    quantity = (double)t.Quantity,
                    stockName = t.StockName,
                    depoAdi = $"{t.FromWarehouse} -> {t.ToWarehouse}",
                    tarih = t.TransferDate,
                    sorumlu = t.TransferredBy,
                    sicaklik = label.Sicaklik ?? sicaklikFromKontrol
                });
            }

            // Added: Find child lots created from this lot (Splitting)
            var childLabels = await _context.ProductLabels
                .Where(x => x.ParentLotNo != null)
                .ToListAsync();
            childLabels = childLabels.Where(x => x.ParentLotNo.Split(',').Select(p => p.Trim()).Contains(lotNo)).ToList();

            foreach (var c in childLabels)
            {
                historyList.Add(new
                {
                    islem = "Parçalama / Çıkış (Alt Lot)",
                    quantity = (double)c.Quantity,
                    stockName = c.StockName,
                    depoAdi = "Alt Lot: " + c.LotNo,
                    tarih = c.CreatedAt ?? DateTime.Now,
                    sorumlu = c.Sorumlu,
                    sicaklik = c.Sicaklik ?? sicaklikFromKontrol
                });
            }

            // Added: Show source lot for child lots
            if (!string.IsNullOrEmpty(label?.ParentLotNo))
            {
                // Sadece en yakın (ilk) parent lotu göster
                var parentLot = label.ParentLotNo.Split(',').Select(p => p.Trim()).FirstOrDefault();
                if (!string.IsNullOrEmpty(parentLot))
                {
                    historyList.Add(new
                    {
                        islem = "Parçalama / Giriş (Kaynak Lot)",
                        quantity = (double)label.Quantity,
                        stockName = label.StockName,
                        depoAdi = "Kaynak Lot: " + parentLot,
                        tarih = label.CreatedAt ?? DateTime.Now,
                        sorumlu = label.Sorumlu
                    });
                }
            }

            if (historyList.Count == 0 || (historyList.Count == (shipments.Count + stockTransfers.Count + childLabels.Count) && shipments.Count > 0))
            {
                string sName = "Ürün";
                double qty = 0;
                string dAdi = "Depo";
                DateTime dt = DateTime.Now;
                string? fSorumlu = null;

                string baseLotNo = lotNo.Contains("-") ? lotNo.Split('-')[0] : lotNo;
                string[] parentLots = !string.IsNullOrEmpty(label?.ParentLotNo) ? label.ParentLotNo.Split(',').Select(x => x.Trim()).ToArray() : new string[0];

                var fallbackLabel = label;
                var receipt = await _context.GoodsReceipts.FirstOrDefaultAsync(x => x.LotNo == lotNo || x.Barcod == lotNo || x.LotNo == baseLotNo || x.Barcod == baseLotNo || (parentLots.Length > 0 && (parentLots.Contains(x.LotNo.Trim()) || parentLots.Contains(x.Barcod.Trim()))));
                var fallbackPrep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == lotNo || x.BatchNo == baseLotNo || (parentLots.Length > 0 && parentLots.Contains(x.BatchNo.Trim())));

                var kesim = await _context.Kesimler.FirstOrDefaultAsync(x =>
                    (x.BatchNo != null && (x.BatchNo.Trim() == lotNo || x.BatchNo.Trim() == baseLotNo || parentLots.Contains(x.BatchNo.Trim()))) ||
                    (x.Barcode != null && (x.Barcode.Trim() == lotNo || x.Barcode.Trim() == baseLotNo || parentLots.Contains(x.Barcode.Trim()))));

                var slaughter = await _context.SlaughterRecords.FirstOrDefaultAsync(x =>
                    (x.BatchNo != null && (x.BatchNo.Trim() == lotNo || x.BatchNo.Trim() == baseLotNo || parentLots.Contains(x.BatchNo.Trim()))) ||
                    (x.Barcode != null && (x.Barcode.Trim() == lotNo || x.Barcode.Trim() == baseLotNo || parentLots.Contains(x.Barcode.Trim()))));

                var slaughterDb = await _context.Slaughters.FirstOrDefaultAsync(x =>
                    x.KupeNo != null && (x.KupeNo.Trim() == lotNo || x.KupeNo.Trim() == baseLotNo || parentLots.Contains(x.KupeNo.Trim())));

                if (fallbackLabel != null)
                {
                    sName = fallbackLabel.StockName ?? sName;
                    qty = fallbackLabel.Quantity;
                    var d = await _context.Depos.FirstOrDefaultAsync(x => x.DepoId == fallbackLabel.DepoId);
                    dAdi = d?.DepoAdi ?? $"Depo-{fallbackLabel.DepoId}";
                    dt = fallbackLabel.CreatedAt ?? DateTime.Now;
                    fSorumlu = fallbackLabel.Sorumlu;
                }
                else if (receipt != null)
                {
                    sName = receipt.StockName ?? sName;
                    qty = receipt.Quantity;
                    dAdi = receipt.DepoAdi ?? dAdi;
                    dt = receipt.AcceptanceDate ?? receipt.CreatedAt ?? dt;
                    fSorumlu = receipt.ReceivedBy;
                }
                else if (fallbackPrep != null)
                {
                    sName = fallbackPrep.ProductName ?? sName;
                    qty = (double)fallbackPrep.TotalAmount;
                    dAdi = "Üretim Deposu";
                    dt = fallbackPrep.CreatedAt;
                    fSorumlu = fallbackPrep.Sorumlu;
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
                    tarih = dt,
                    sorumlu = fSorumlu,
                    ingredients = fallbackPrep?.IngredientsData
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
    

        [HttpGet("api/GetDepos")]
        public async Task<IActionResult> GetDepos()
        {
            var list = await _context.Depos.ToListAsync();
            return Ok(list);
        }
    }
}























































































































