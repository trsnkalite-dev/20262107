using AnteMortemAPİ.Context;
using AnteMortemAPİ.Controllers;
using AnteMortemAPİ.Dto.AnteMortemDto;
using AnteMortemAPİ.Entitity;
using AnteMortemAPİ.Service;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Reflection;

namespace AnteMortemAPİ.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AnteMortemReportController : ControllerBase
    {
        private readonly Apicontext _context;
        private readonly IEmailService _emailService;
        private readonly IPdfService _pdfService;

        public AnteMortemReportController(Apicontext context, IEmailService emailService, IPdfService pdfService)
        {
            _context = context;
            _emailService = emailService;
            _pdfService = pdfService;
        }

        [HttpGet]
        public IActionResult anteMortemReportList()
        {
            var values = _context.AnteMortemReports.ToList();
            return Ok(values);
        }
       

        [HttpPost("SendAnteMortemReports")]
        public async Task<IActionResult> SendAnteMortemReports(
    [FromBody] SendAnteMortemReportsRequest request)
        {
            try
            {
                if (request.ReportIds == null || !request.ReportIds.Any())
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "En az bir rapor seçiniz."
                    });
                }

                // PDF oluştur
                var pdfBytes = await _pdfService.GeneratePdfAsync(
                    request.ReportIds,
                    Request);

                // Mail gönder
                await _emailService.SendWithAttachmentAsync(
                    request.To,
                    request.Subject,
                    request.Body,
                    pdfBytes,
                    "AnteMortemRaporlari.pdf");

                return Ok(new
                {
                    success = true,
                    message = $"{request.ReportIds.Count} rapor başarıyla PDF ekli olarak gönderildi."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = ex.Message,
                    inner = ex.InnerException?.Message
                });
            }
        }

        [HttpPost]
        public IActionResult CreateAnteMortemReport([FromBody] AnteMortemReport anteMortemReport)
        {
            if (anteMortemReport == null)
            {
                return BadRequest("Veri boş geldi.");
            }

            try
            {
                _context.AnteMortemReports.Add(anteMortemReport);
                _context.SaveChanges();
                return Ok();
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = ex.Message,
                    detail = ex.InnerException?.Message
                });
            }
        }

        [HttpDelete]
        public IActionResult DeleteAnteMortemReport(int id)
        {
            var value = _context.AnteMortemReports.Find(id);
            _context.AnteMortemReports.Remove(value);
            _context.SaveChanges();
            return Ok("Şef sistemden silindi");
        }

        [HttpGet("GetAnteMortemReport")]
        public IActionResult GetAnteMortemReport(int id)
        {
            return Ok(_context.AnteMortemReports.Find(id));
        }

        [HttpPut]
        public IActionResult UpdateAnteMortemReport(AnteMortemReport AnteMortemReport)
        {
            _context.AnteMortemReports.Update(AnteMortemReport);
            _context.SaveChanges();
            return Ok("Şef güncelleme işlemi başarılı");
        }
        
        [HttpGet("ByKupeNo/{kupeNo}")]
        public async Task<IActionResult> GetByKupeNo(string kupeNo)
        {
            var record = await _context.AnteMortemReports
                .FirstOrDefaultAsync(x =>
                    x.HayvanSayisiKulakKupeleri != null &&
                    x.HayvanSayisiKulakKupeleri.Contains(kupeNo));

            if (record == null)
                return NotFound();

            return Ok(record);
        }
    }
}
