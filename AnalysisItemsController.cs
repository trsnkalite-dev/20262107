using AnteMortemAPİ.Context;
using AnteMortemAPİ.Entitity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AnteMortemAPİ.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AnalysisItemsController : ControllerBase
    {
        private readonly Apicontext _context;

        public AnalysisItemsController(Apicontext context)
        {
            _context = context;
        }

        // GET: api/AnalysisItems
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var values = await _context.AnalysisItems
                .Include(x => x.AnalysisReport)
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            return Ok(values);
        }

        // GET: api/AnalysisItems/5
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var value = await _context.AnalysisItems
                .Include(x => x.AnalysisReport)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (value == null)
                return NotFound();

            return Ok(value);
        }

        // POST: api/AnalysisItems
        [HttpPost]
        public async Task<IActionResult> Create(
            [FromBody] AnalysisItem model)
        {
            if (model == null)
                return BadRequest();

            var reportExists = await _context.AnalysisReports
                .AnyAsync(x => x.Id == model.AnalysisReportId);

            if (!reportExists)
            {
                return BadRequest(new
                {
                    message = "AnalysisReport bulunamadı"
                });
            }

            model.AnalysisReport = null;

            _context.AnalysisItems.Add(model);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "AnalysisItem oluşturuldu",
                id = model.Id
            });
        }

        // PUT: api/AnalysisItems/5
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(
            int id,
            [FromBody] AnalysisItem model)
        {
            var value = await _context.AnalysisItems
                .FirstOrDefaultAsync(x => x.Id == id);

            if (value == null)
                return NotFound();

            value.AnalysisName = model.AnalysisName;
            value.LimitValue = model.LimitValue;
            value.Result = model.Result;
            value.Sonuc = model.Sonuc;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "AnalysisItem güncellendi"
            });
        }

        // DELETE: api/AnalysisItems/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var value = await _context.AnalysisItems
                .FirstOrDefaultAsync(x => x.Id == id);

            if (value == null)
                return NotFound();

            _context.AnalysisItems.Remove(value);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "AnalysisItem silindi"
            });
        }

    
    }
}
