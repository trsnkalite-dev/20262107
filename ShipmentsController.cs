using AnteMortemAPİ.Context;
using AnteMortemAPİ.Dto.ShipmentDtos;
using AnteMortemAPİ.Entitity;
using AnteMortemAPİ.Migrations;
using AnteMortemWeb.UI.Context;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static AnteMortemAPİ.Dto.ShipmentDtos.ShipmentDto;

namespace AnteMortemWeb.UI.Controllers.Api
{
    [Route("api/shipments")]
    [ApiController]
    public class ShipmentApiController : ControllerBase
    {
        private readonly Apicontext _context;

        public ShipmentApiController(Apicontext context)
        {
            _context = context;
        }

        private string? ValidateTemperatures(double? productTemp, double? vehicleTemp, string preservationType)
        {
            if (productTemp.HasValue)
            {
                if (productTemp < -20 || productTemp > 15)
                {
                    return "Ürün sıcaklığı en fazla +15 °C, en az -20 °C olabilir. (Girilen: " + productTemp + "°C)";
                }

                string pres = preservationType?.ToUpperInvariant()?.Trim() ?? "";
                if (pres.Contains("TAZE") || pres.Contains("SOĞUTULMUŞ") || pres.Contains("SOGUTULMUS"))
                {
                    if (productTemp < -5 || productTemp > 15)
                    {
                        return "Muhafaza durumu 'TAZE' veya 'SOĞUTULMUŞ' ise ürün sıcaklık aralığı -5°C ile +15°C aralığında olmalıdır. (Girilen: " + productTemp + "°C)";
                    }
                }
                else if (pres.Contains("DONUK"))
                {
                    if (productTemp < -20 || productTemp > -10)
                    {
                        return "Muhafaza durumu 'DONUK' ise ürün sıcaklık aralığı -10°C ile -20°C aralığında olmalıdır. (Girilen: " + productTemp + "°C)";
                    }
                }
            }

            if (vehicleTemp.HasValue)
            {
                if (vehicleTemp < -20 || vehicleTemp > 15)
                {
                    return "Araç sıcaklığı en fazla +15 °C, en az -20 °C olabilir. (Girilen: " + vehicleTemp + "°C)";
                }
            }

            return null; // Valid
        }

        private async Task<(string? MuhafazaDurumu, string? Sorumlu)> ResolveLabelInfo(string? batchNo)
        {
            if (string.IsNullOrWhiteSpace(batchNo))
                return (null, null);

            var label = await _context.ProductLabels
                .Where(x => (x.LotNo == batchNo || x.Barcod == batchNo) && x.AktifMi)
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync();

            if (label == null) return (null, null);

            string? muhafaza = label.MuhafazaDurumu;
            string? sorumlu = label.Sorumlu;

            if (string.IsNullOrWhiteSpace(muhafaza) || string.IsNullOrWhiteSpace(sorumlu))
            {
                if (!string.IsNullOrWhiteSpace(label.ParentLotNo))
                {
                    var parentInfo = await ResolveLabelInfo(label.ParentLotNo);
                    if (string.IsNullOrWhiteSpace(muhafaza)) muhafaza = parentInfo.MuhafazaDurumu;
                    if (string.IsNullOrWhiteSpace(sorumlu)) sorumlu = parentInfo.Sorumlu;
                }

                if (string.IsNullOrWhiteSpace(muhafaza) || string.IsNullOrWhiteSpace(sorumlu))
                {
                    var prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == batchNo);
                    if (prep != null)
                    {
                        if (string.IsNullOrWhiteSpace(muhafaza)) muhafaza = prep.MuhafazaDurumu;
                        if (string.IsNullOrWhiteSpace(sorumlu)) sorumlu = prep.Sorumlu;
                    }
                }
            }

            return (muhafaza, sorumlu);
        }

        [HttpGet]
        public async Task<IActionResult> GetShipments(int? page, int? limit)
        {
            var query = _context.Shipments.OrderByDescending(s => s.CreatedAt);
            int total = await query.CountAsync();

            if (page.HasValue && limit.HasValue)
            {
                query = (IOrderedQueryable<ShipmentControl>)query.Skip((page.Value - 1) * limit.Value).Take(limit.Value);
            }

            var shipments = await query.ToListAsync();

            var results = shipments.Select(x => new ResultShipmentDto
            {
                Id = x.Id,
                Date = x.Date.Value,
                CustomerName = x.CustomerName,
                ProductName = x.ProductName,
                PreservationType = x.PreservationType,
                BatchNo = x.BatchNo,
                ProductTemp = x.ProductTemp,
                VehicleTemp = x.VehicleTemp,
                GeneralStatus = x.GeneralStatus,
                NumberPlate = x.NumberPlate,
                DriverName = x.DriverName,
                ExpiryDate = x.ExpiryDate.Value,
                TraceabilityBarcode = x.TraceabilityBarcode,
                ApprovedBy = x.ApprovedBy,
                PreparedBy = x.PreparedBy,
                Quantity = x.Quantity,
                Email = x.Email,
                Sorumlu = x.Sorumlu,
                MuhafazaDurumu=x.MuhafazaDurumu,
              
                
            }).ToList();

            if (page.HasValue && limit.HasValue)
            {
                return Ok(new PaginatedShipmentDto { Data = results, Total = total });
            }

            return Ok(results);
        }

        [HttpPost]
        public async Task<IActionResult> CreateShipment([FromBody] CreateShipmentDto dto)
        {
            var tempError =  ValidateTemperatures( dto.ProductTemp, dto.VehicleTemp, dto.PreservationType);
            if (tempError != null)
            {
                return BadRequest(tempError);
            }

            try
            {
                // 1. Stoktan Düşme
                var stock = await _context.AnlikStoks.FirstOrDefaultAsync(x =>
                    x.StockName == dto.ProductName && x.LotNo == dto.BatchNo);

                if (stock != null && dto.Quantity.HasValue)
                {
                    stock.Quantity -= (double)dto.Quantity.Value;
                    if (stock.Quantity < 0) stock.Quantity = 0;
                }

                // 2. Sevkiyatı Kaydet
                var info = await ResolveLabelInfo(dto.BatchNo);

                var shipment = new ShipmentControl
                {
                    Date = dto.Date,
                    CustomerName = dto.CustomerName,
                    ProductName = dto.ProductName,
                    PreservationType = dto.PreservationType,
                    BatchNo = dto.BatchNo,
                    ProductTemp = dto.ProductTemp,
                    VehicleTemp = dto.VehicleTemp,
                    GeneralStatus = dto.GeneralStatus,
                    NumberPlate = dto.NumberPlate,
                    DriverName = dto.DriverName,
                    ExpiryDate = dto.ExpiryDate,
                    TraceabilityBarcode = dto.TraceabilityBarcode,
                    ApprovedBy = dto.ApprovedBy,
                    PreparedBy = dto.PreparedBy,
                    Quantity = dto.Quantity,
                    Email = dto.Email,
                    Sorumlu = dto.Sorumlu ?? info.Sorumlu,
                    MuhafazaDurumu = info.MuhafazaDurumu
                };

                _context.Shipments.Add(shipment);
                await _context.SaveChangesAsync();

                return Ok(shipment);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        
        [HttpPost("bulk")]
        public async Task<IActionResult> BulkCreateShipment([FromBody] CreateBulkShipmentDto dto)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                if (dto.Items == null || !dto.Items.Any())
                    return BadRequest("Sevk edilecek ürün bulunamadı.");

                foreach (var item in dto.Items)
                {
                    //------------------------------------------------------
                    // PRODUCT LABEL
                    //------------------------------------------------------

                    var label = await _context.ProductLabels
                        .OrderByDescending(x => x.CreatedAt)
                        .FirstOrDefaultAsync(x =>
                            x.LotNo == item.BatchNo ||
                            x.Barcod == item.BatchNo);

                    if (label == null)
                        return BadRequest($"'{item.BatchNo}' lotu bulunamadı.");

                    //------------------------------------------------------
                    // ÜRÜN SICAKLIĞINI BELİRLE
                    //------------------------------------------------------

                    double? productTemp = item.ProductTemp;

                    if (!productTemp.HasValue)
                    {
                        // 1- Etiketten
                        productTemp = label.Sicaklik;

                        // 2- Ürün sıcaklık kontrolünden
                        if (!productTemp.HasValue)
                        {
                            productTemp = await _context.UrunSicaklikKontrolleri
                                .Where(x => x.PartiNo == label.LotNo)
                                .OrderByDescending(x => x.Id)
                                .Select(x => x.OlculenSicaklik)
                                .FirstOrDefaultAsync();
                        }

                        // 3- Varsayılan
                        if (!productTemp.HasValue)
                        {
                            string muhafaza = (label.MuhafazaDurumu ?? "")
                                .Trim()
                                .ToUpperInvariant();

                            if (muhafaza.Contains("DONUK"))
                                productTemp = -10;

                            else
                                productTemp = 4;
                        }
                    }

                    //------------------------------------------------------
                    // SICAKLIK KONTROLÜ
                    //------------------------------------------------------

                    var tempError = ValidateTemperatures(productTemp, item.VehicleTemp,
              label.MuhafazaDurumu);

                    if (tempError != null)
                        return BadRequest(tempError);

                    //------------------------------------------------------
                    // STOK
                    //------------------------------------------------------

                    var stock = await _context.AnlikStoks
                        .FirstOrDefaultAsync(x =>
                            x.LotNo == label.LotNo ||
                            x.Barcod == label.Barcod);

                    double sevkMiktari = (double)(item.Quantity ?? 0);

                    if (stock != null)
                    {
                        stock.Quantity -= sevkMiktari;

                        if (stock.Quantity < 0)
                            stock.Quantity = 0;
                    }

                    //------------------------------------------------------
                    // PRODUCT LABEL
                    //------------------------------------------------------

                    label.Quantity -= sevkMiktari;

                    if (label.Quantity <= 0)
                    {
                        label.Quantity = 0;
                        label.AktifMi = false;
                    }

                    //------------------------------------------------------
                    // PRODUCT PREPARATION
                    //------------------------------------------------------

                    var prep = await _context.ProductPreparations
                        .FirstOrDefaultAsync(x => x.BatchNo == label.LotNo);

                    if (prep != null)
                        prep.TotalAmount = (decimal)label.Quantity;

                    //------------------------------------------------------
                    // TRANSFER
                    //------------------------------------------------------

                    _context.Transfers.Add(new Transfer
                    {
                        ProductLabelId = label.Id,
                        Tarih = DateTime.Now,
                        Islem = "SEVKIYAT",
                        Quantity = sevkMiktari,
                        StockName = label.StockName,
                        DepoId = label.DepoId,
                        DepoAdi = "SEVK EDİLDİ"
                    });

                    //------------------------------------------------------
                    // SHIPMENT
                    //------------------------------------------------------

                    _context.Shipments.Add(new ShipmentControl
                    {
                        Date = dto.Date,
                        CustomerName = dto.CustomerName,
                        ProductName = label.StockName,
                        PreservationType = label.MuhafazaDurumu,
                        BatchNo = label.LotNo,
                        ProductTemp = productTemp,
                        VehicleTemp = item.VehicleTemp,
                        GeneralStatus = item.GeneralStatus,
                        NumberPlate = dto.NumberPlate,
                        DriverName = dto.DriverName,
                        ExpiryDate = label.ExpiryDate,
                        TraceabilityBarcode = label.Barcod,
                        ApprovedBy = dto.ApprovedBy,
                        PreparedBy = dto.PreparedBy,
                        Quantity = (decimal)sevkMiktari,
                        Email = dto.Email,
                        MuhafazaDurumu = label.MuhafazaDurumu,
                        Sorumlu = label.Sorumlu
                    });
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    Success = true,
                    Message = "Toplu sevkiyat başarıyla oluşturuldu."
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                return BadRequest(new
                {
                    Success = false,
                    Message = ex.Message,
                    Inner = ex.InnerException?.Message
                });
            }
        }


        [HttpGet("{id}")]
        public async Task<ActionResult<ShipmentControl>> GetShipment(int id)
        {
            var shipment = await _context.Shipments.FindAsync(id);
            if (shipment == null) return NotFound();
            return shipment;
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteShipment(int id)
        {
            var shipment = await _context.Shipments.FindAsync(id);
            if (shipment == null) return NotFound();

            _context.Shipments.Remove(shipment);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateShipment(int id, [FromBody] UpdateShipmentDto dto)
        {
            if (id != dto.Id) return BadRequest();

            var tempError = ValidateTemperatures(dto.ProductTemp, dto.VehicleTemp, dto.PreservationType);
            if (tempError != null)
            {
                return BadRequest(tempError);
            }

            var shipment = await _context.Shipments.FindAsync(id);
            if (shipment == null) return NotFound();

            shipment.Date = dto.Date;
            shipment.CustomerName = dto.CustomerName;
            shipment.ProductName = dto.ProductName;
            shipment.PreservationType = dto.PreservationType;
            shipment.BatchNo = dto.BatchNo;
            shipment.ProductTemp = dto.ProductTemp;
            shipment.VehicleTemp = dto.VehicleTemp;
            shipment.GeneralStatus = dto.GeneralStatus;
            shipment.NumberPlate = dto.NumberPlate;
            shipment.DriverName = dto.DriverName;
            shipment.ExpiryDate = dto.ExpiryDate;
            shipment.TraceabilityBarcode = dto.TraceabilityBarcode;
            shipment.ApprovedBy = dto.ApprovedBy;
            shipment.PreparedBy = dto.PreparedBy;
            shipment.Quantity = dto.Quantity;
            shipment.Email = dto.Email;

            string? resolvedSorumlu = dto.Sorumlu;
            if (string.IsNullOrEmpty(resolvedSorumlu) && !string.IsNullOrEmpty(dto.BatchNo))
            {
                var label = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == dto.BatchNo || x.Barcod == dto.BatchNo);
                if (label != null)
                {
                    resolvedSorumlu = label.Sorumlu;
                    if (string.IsNullOrEmpty(resolvedSorumlu) && !string.IsNullOrEmpty(label.ParentLotNo))
                    {
                        var parentL = await _context.ProductLabels.FirstOrDefaultAsync(x => x.LotNo == label.ParentLotNo);
                        if (parentL != null)
                        {
                            resolvedSorumlu = parentL.Sorumlu;
                        }
                    }
                }
                if (string.IsNullOrEmpty(resolvedSorumlu))
                {
                    var prep = await _context.ProductPreparations.FirstOrDefaultAsync(x => x.BatchNo == dto.BatchNo);
                    resolvedSorumlu = prep?.Sorumlu;
                }
            }
            shipment.Sorumlu = resolvedSorumlu;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ShipmentExists(id)) return NotFound();
                throw;
            }

            return NoContent();
        }

        private bool ShipmentExists(int id)
        {
            return _context.Shipments.Any(e => e.Id == id);
        }

        [HttpPost("bulk-update")]
        public async Task<IActionResult> BulkUpdateShipments([FromBody] BulkUpdateShipmentsDto dto)
        {
            if (dto == null || dto.ShipmentIds == null || dto.ShipmentIds.Count == 0)
            {
                return BadRequest("Güncellenecek sevkiyat seçilmedi.");
            }

            var shipments = await _context.Shipments.Where(x => dto.ShipmentIds.Contains(x.Id)).ToListAsync();
            if (shipments.Count == 0)
            {
                return NotFound("Veritabanında eşleşen sevkiyat bulunamadı.");
            }

            // Perform validation first for all shipments
            foreach (var shipment in shipments)
            {
                string pres = dto.UpdatePreservationType ? dto.PreservationType : shipment.PreservationType;
                double? prodTemp = (double?)(dto.UpdateProductTemp ? dto.ProductTemp : shipment.ProductTemp);
               double? vehTemp = (double?)(dto.UpdateVehicleTemp ? dto.VehicleTemp : shipment.VehicleTemp);

                var tempError = ValidateTemperatures( prodTemp, vehTemp, pres);
                if (tempError != null)
                {
                    return BadRequest($"Sıcaklık Hatası ({shipment.CustomerName} - {shipment.ProductName}): {tempError}");
                }
            }

            // Apply updates
            foreach (var shipment in shipments)
            {
                if (dto.UpdateDate && dto.Date.HasValue) shipment.Date = dto.Date.Value;
                if (dto.UpdateCustomerName) shipment.CustomerName = dto.CustomerName;
                if (dto.UpdateProductTemp) shipment.ProductTemp = dto.ProductTemp;
                if (dto.UpdateVehicleTemp) shipment.VehicleTemp = dto.VehicleTemp;
                if (dto.UpdatePreservationType) shipment.PreservationType = dto.PreservationType;
                if (dto.UpdateGeneralStatus) shipment.GeneralStatus = dto.GeneralStatus;
                if (dto.UpdateNumberPlate) shipment.NumberPlate = dto.NumberPlate;
                if (dto.UpdateDriverName) shipment.DriverName = dto.DriverName;
                if (dto.UpdateApprovedBy) shipment.ApprovedBy = dto.ApprovedBy;
                if (dto.UpdatePreparedBy) shipment.PreparedBy = dto.PreparedBy;
                if (dto.UpdateEmail) shipment.Email = dto.Email;
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true, updatedCount = shipments.Count });
        }
        [HttpGet("lot-info/{lotNo}")]
        public async Task<IActionResult> GetLotInfo(string lotNo)
        {
            var label = await _context.ProductLabels
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync(x =>
                    x.LotNo == lotNo ||
                    x.Barcod == lotNo);

            if (label == null)
                return NotFound();

            double sicaklik = label.Sicaklik ??
                              (label.MuhafazaDurumu == "DONUK" ? -18 : 4);

            return Ok(new
            {
                ProductName = label.StockName,
                Sicaklik = sicaklik,
                Muhafaza = label.MuhafazaDurumu,
                SKT = label.ExpiryDate,
                Sorumlu = label.Sorumlu
            });
        }
    }
}



