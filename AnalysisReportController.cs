
using AnteMortemAPİ.Context;
using AnteMortemAPİ.Dto.AnalysisReportDto;
using AnteMortemAPİ.Entitity;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace AnteMortemAPİ.Controllers
{
    [Route("api/[controller]")]
    [ApiController]

    public class AnalysisReportController : ControllerBase
    {
        private readonly Apicontext _context;

        public AnalysisReportController(Apicontext context)
        {
            _context = context;
        }


        public class CsvUploadRequest
        {
            public IFormFile File { get; set; }
        }

        [HttpGet("dashboard")]
        public async Task<IActionResult> Dashboard()
        {
            var reports = await _context.AnalysisReports.Include(x => x.Analyses).ToListAsync();
            var results = reports.Select(x => new ResultAnalysisReportDto
            {
                Id = x.Id,
                ReportNo = x.ReportNo,
                ReportDate = x.ReportDate,
                AnalysisType = x.AnalysisType,
                ProductName = x.ProductName,
                SamplingLocation = x.SamplingLocation,
                LotNo = x.LotNo,
                ProductionDate = x.ProductionDate,
                ExpiryDate = x.ExpiryDate,
                Analyses = x.Analyses.Select(a => new ResultAnalysisReportDto.AnalysisItemDto
                {
                    Id = a.Id,
                    AnalysisName = a.AnalysisName,
                    LimitValue = a.LimitValue,
                    Result = a.Result,
                    Sonuc = a.Sonuc,
                    Positive = a.Positive,
                    AnalysisReportId = a.AnalysisReportId
                }).ToList()
            }).ToList();

            return Ok(results);
        }

        [HttpGet("GetAnalysisReport")]
        public async Task<IActionResult> GetAnalysisReport(int id)
        {
            var report = await _context.AnalysisReports
                .Include(x => x.Analyses)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (report == null)
            {
                return NotFound();
            }

            var result = new ResultAnalysisReportDto
            {
                Id = report.Id,
                ReportNo = report.ReportNo,
                ReportDate = report.ReportDate,
                AnalysisType = report.AnalysisType,
                ProductName = report.ProductName,
                SamplingLocation = report.SamplingLocation,
                LotNo = report.LotNo,
                ProductionDate = report.ProductionDate,
                ExpiryDate = report.ExpiryDate,
                Analyses = report.Analyses.Select(a => new ResultAnalysisReportDto.AnalysisItemDto
                {
                    Id = a.Id,
                    AnalysisName = a.AnalysisName,
                    LimitValue = a.LimitValue,
                    Result = a.Result,
                    Sonuc = a.Sonuc,
                    Positive = a.Positive,
                    AnalysisReportId = a.AnalysisReportId
                }).ToList()
            };

            return Ok(result);
        }

        [HttpGet]
        public async Task<IActionResult> GetAllAnalysisReports(int? page, int? limit)
        {
            var query = _context.AnalysisReports.Include(x => x.Analyses).OrderByDescending(x => x.ReportDate);
            int total = await query.CountAsync();

            if (page.HasValue && limit.HasValue)
            {
                query = (IOrderedQueryable<AnalysisReport>)query.Skip((page.Value - 1) * limit.Value).Take(limit.Value);
            }

            var reports = await query.ToListAsync();
            var results = reports.Select(x => new ResultAnalysisReportDto
            {
                Id = x.Id,
                ReportNo = x.ReportNo,
                ReportDate = x.ReportDate,
                AnalysisType = x.AnalysisType,
                ProductName = x.ProductName,
                SamplingLocation = x.SamplingLocation,
                LotNo = x.LotNo,
                ProductionDate = x.ProductionDate,
                ExpiryDate = x.ExpiryDate,
                Analyses = x.Analyses.Select(a => new ResultAnalysisReportDto.AnalysisItemDto
                {
                    Id = a.Id,
                    AnalysisName = a.AnalysisName,
                    LimitValue = a.LimitValue,
                    Result = a.Result,
                    Sonuc = a.Sonuc,
                    Positive = a.Positive,
                    AnalysisReportId = a.AnalysisReportId
                }).ToList()
            }).ToList();

            if (page.HasValue && limit.HasValue)
            {
                return Ok(new { data = results, total = total });
            }

            return Ok(results);
        }

        [HttpPost("upload-analysis-report-csv")]
        public async Task<IActionResult> UploadAnalysisReportCsv(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("Dosya seçilmedi");

            int addedCount = 0;

            using var reader = new StreamReader(file.OpenReadStream());

            bool firstLine = true;

            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync();

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                // Header geç
                if (firstLine)
                {
                    firstLine = false;
                    continue;
                }

                // CSV ;
                var columns = line.Split(';');

                if (columns.Length < 10)
                    continue;

                // Temizlik
                for (int i = 0; i < columns.Length; i++)
                {
                    columns[i] = columns[i]
                        .Replace("\"", "")
                        .Trim();
                }

                DateTime reportDate;
                DateTime? productionDate = null;
                DateTime? expiryDate = null;

                DateTime.TryParse(columns[2], out reportDate);

                if (DateTime.TryParse(columns[6], out var parsedProduction))
                {
                    productionDate = parsedProduction;
                }

                if (DateTime.TryParse(columns[7], out var parsedExpiry))
                {
                    expiryDate = parsedExpiry;
                }

                // Aynı rapor varsa tekrar ekleme
                var exists = await _context.AnalysisReports
                    .AnyAsync(x => x.ReportNo == columns[1]);

                if (exists)
                    continue;

                var report = new AnalysisReport
                {
                    ReportNo = columns[1],
                    ReportDate = reportDate,
                    AnalysisType = columns[3],
                    ProductName = columns[4],
                    SamplingLocation = columns[5],
                    ProductionDate = productionDate,
                    ExpiryDate = expiryDate,
                    LotNo = columns[8],
                    Sonuc = columns[9]
                };

                _context.AnalysisReports.Add(report);
                addedCount++;
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "AnalysisReport CSV başarıyla aktarıldı",
                addedCount = addedCount
            });
        }

        [HttpPost("upload-analysis-items-csv")]
        public async Task<IActionResult> UploadAnalysisItemsCsv(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("Dosya seçilmedi");

            int addedCount = 0;

            using var reader = new StreamReader(file.OpenReadStream());

            bool firstLine = true;

            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync();

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (firstLine)
                {
                    firstLine = false;
                    continue;
                }

                // Önce ; dene
                var columns = line.Split(';');

                // Eğer tek kolon çıktıysa , dene
                if (columns.Length == 1)
                {
                    columns = line.Split(',');
                }

                if (columns.Length < 5)
                    continue;

                for (int i = 0; i < columns.Length; i++)
                {
                    columns[i] = columns[i]
                        .Replace("\"", "")
                        .Trim();
                }

                string reportNo = columns[0].Replace("\uFEFF", "").Trim();

                var report = await _context.AnalysisReports
                    .FirstOrDefaultAsync(x => x.ReportNo.Trim() == reportNo.Trim());

                if (report == null)
                    continue;

                var item = new AnalysisItem
                {
                    AnalysisName = columns[0],
                    LimitValue = columns[1],
                    Result = columns[2],
                    Sonuc = columns[3],
                    AnalysisReportId = report.Id
                };

                _context.AnalysisItems.Add(item);
                addedCount++;
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "AnalysisItems CSV başarıyla aktarıldı",
                addedCount = addedCount
            });
        }

        [HttpPost]
        [Consumes("application/json")]
        public async Task<IActionResult> Create(
       [FromBody] CreateAnalysisReportDto model)
        {
            try
            {
                if (model == null)
                    return BadRequest("Model boş geldi");

                model.Analyses ??= new List<CreateAnalysisItemDto>();

                var report = new AnalysisReport
                {
                    ReportNo = model.ReportNo,
                    ReportDate = model.ReportDate,
                    AnalysisType = model.AnalysisType,
                    ProductName = model.ProductName,
                    SamplingLocation = model.SamplingLocation,
                    LotNo = model.LotNo,
                    ProductionDate = model.ProductionDate,
                    ExpiryDate = model.ExpiryDate,
                    Sonuc = model.Sonuc,

                    Analyses = new List<AnalysisItem>()
                };

                foreach (var item in model.Analyses)
                {
                    report.Analyses.Add(new AnalysisItem
                    {
                        AnalysisName = item.AnalysisName,
                        LimitValue = item.LimitValue,
                        Result = item.Result,
                        Sonuc = item.Sonuc,
                         Positive = item.Positive
                    });
                }

                _context.AnalysisReports.Add(report);

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Kayıt başarılı"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = ex.Message,
                    inner = ex.InnerException?.Message
                });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteAnalysisReport(int id)
        {
            var items = await _context.AnalysisItems.Where(x => x.AnalysisReportId == id).ToListAsync();
            if (items.Any())
            {
                _context.AnalysisItems.RemoveRange(items);
            }

            var report = await _context.AnalysisReports.FindAsync(id);
            if (report != null)
            {
                _context.AnalysisReports.Remove(report);
            }
            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpPut]
        public async Task<IActionResult> Update([FromBody] UpdateAnalysisReportDto model)
        {
            var report = await _context.AnalysisReports
                .Include(x => x.Analyses)
                .FirstOrDefaultAsync(x => x.Id == model.Id);

            if (report == null)
            {
                return NotFound();
            }

            report.ReportNo = model.ReportNo;
            report.ReportDate = model.ReportDate;
            report.AnalysisType = model.AnalysisType;
            report.ProductName = model.ProductName;
            report.SamplingLocation = model.SamplingLocation;
            report.LotNo = model.LotNo;
            report.ProductionDate = model.ProductionDate;
            report.ExpiryDate = model.ExpiryDate;

            // Update items - simplest way is to remove and re-add for this kind of DTO
            _context.AnalysisItems.RemoveRange(report.Analyses);

            if (model.Analyses != null)
            {
                foreach (var item in model.Analyses)
                {
                    report.Analyses.Add(new AnalysisItem
                    {
                        AnalysisName = item.AnalysisName,
                        LimitValue = item.LimitValue,
                        Result = item.Result,
                        Sonuc = item.Sonuc,
                         Positive = item.Positive
                    });
                }
            }

            await _context.SaveChangesAsync();
            return Ok();
        } }
    }
