using AnteMortemWeb.UI.Dtos.AnteMortemReportDto;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Text;

namespace AnteMortemWeb.UI.Controllers
{
    public class AnteMortemReportController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public AnteMortemReportController(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        public async Task<IActionResult> Index()
        {
            var client = _httpClientFactory.CreateClient();
            var responseMessage = await client.GetAsync("https://localhost:7194/api/AnteMortemReport");

            if (responseMessage.IsSuccessStatusCode)
            {
                var jsonData = await responseMessage.Content.ReadAsStringAsync();
                var values = JsonConvert.DeserializeObject<List<ResultAnteMortemReportDto>>(jsonData);
                return View(values);
            }

            return View(new List<ResultAnteMortemReportDto>());
        }
        [HttpGet]
        public async Task<IActionResult> PdfContent(int id)
        {
            if (id <= 0)
                return Content("Hatalı Id : " + id);

            var client = _httpClientFactory.CreateClient();

            var response = await client.GetAsync(
                $"https://localhost:7194/api/AnteMortemReport/GetAnteMortemReport?id={id}");

            if (!response.IsSuccessStatusCode)
                return Content("API Hatası : " + response.StatusCode);

            var json = await response.Content.ReadAsStringAsync();

            if (string.IsNullOrWhiteSpace(json))
                return Content("API boş veri döndürdü.");

            var value = JsonConvert.DeserializeObject<ResultAnteMortemReportDto>(json);

            if (value == null)
                return Content("Deserialize başarısız.");

            return View(value);
        }

        public async Task<IActionResult> PdfBatch(List<int> ids)
        {
            var client = _httpClientFactory.CreateClient();

            var models = new List<ResultAnteMortemReportDto>();

            foreach (var id in ids)
            {
                var response = await client.GetAsync(
                    $"https://localhost:7194/api/AnteMortemReport/GetAnteMortemReport?id={id}");

                if (!response.IsSuccessStatusCode)
                    continue;

                var json = await response.Content.ReadAsStringAsync();

                var item = JsonConvert.DeserializeObject<ResultAnteMortemReportDto>(json);

                if (item != null)
                    models.Add(item);
            }

            return View(models);
        }


        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var client = _httpClientFactory.CreateClient();
            var response = await client.GetAsync("https://localhost:7194/api/AnteMortemReport/GetAnteMortemReport?id=" + id);

            if (!response.IsSuccessStatusCode)
            {
                return View();
            }

            var jsonData = await response.Content.ReadAsStringAsync();
            var value = JsonConvert.DeserializeObject<ResultAnteMortemReportDto>(jsonData);

            if (value == null)
            {
                return RedirectToAction("Index");
            }

            return View(value);
        }




        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Create(CreateAnteMortemReportDto model)
        {


            var client = _httpClientFactory.CreateClient();

            var jsonData = JsonConvert.SerializeObject(model);

            StringContent content = new StringContent(jsonData, Encoding.UTF8, "application/json");

            var response = await client.PostAsync("https://localhost:7194/api/AnteMortemReport", content);

            if (response.IsSuccessStatusCode)
            {
                return RedirectToAction("Index");
            }

            return View(model);
        }
       
        [HttpGet]
        public async Task<IActionResult> DetailsByKupeNo(string kupeNo)
        {
            var client = _httpClientFactory.CreateClient();

            var response = await client.GetAsync(
                $"https://localhost:7194/api/AnteMortemReport/ByKupeNo/{kupeNo}");

            if (!response.IsSuccessStatusCode)
            {
                return RedirectToAction("Index");
            }

            var jsonData = await response.Content.ReadAsStringAsync();

            var value = JsonConvert.DeserializeObject<ResultAnteMortemReportDto>(jsonData);

            return View("Details", value);
        }

        public async Task<IActionResult> Delete(int id)
        {
            var client = _httpClientFactory.CreateClient();
            await client.DeleteAsync("https://localhost:7194/api/AnteMortemReport?id=" + id);
            return RedirectToAction("Index");
        }
        [HttpGet]
        public async Task<IActionResult> Update(int id)
        {
            var client = _httpClientFactory.CreateClient();
            var responseMessage = await client.GetAsync("https://localhost:7194/api/AnteMortemReport/GetAnteMortemReport?id=" + id);
            var jsonData = await responseMessage.Content.ReadAsStringAsync();
            var value = JsonConvert.DeserializeObject<GetAnteMortemReportByIdDto>(jsonData);
            return View(value);
        }


        [HttpPost]
        public async Task<IActionResult> UpdateFeature(UpdateAnteMortemReportDto updateFeatureDto)
        {
            var client = _httpClientFactory.CreateClient();
            var jsonData = JsonConvert.SerializeObject(updateFeatureDto);
            StringContent stringContent = new StringContent(jsonData, Encoding.UTF8, "application/json");
            await client.PutAsync("https://localhost:7194/api/AnteMortemReport", stringContent);
            return RedirectToAction("FeatureList");
        }
        [HttpPost]
        public IActionResult SendSelectedReports(List<int> ids, string to, string subject, string body)
        {
            // TODO: Implement email sending logic
            Console.WriteLine($"Sending email for reports: {string.Join(", ", ids)}. To: {to}, Subject: {subject}, Body: {body}");
            return Ok();
        }
        private string CreateMailBody(int raporSayisi)
        {
            return $@"
    <div style='font-family:Arial,Helvetica,sans-serif;font-size:14px;color:#333'>

        <h2 style='color:#0B7A3E;margin-bottom:20px'>
            TARSAN ET ÜRÜNLERİ
        </h2>

        <p>Sayın Yetkili,</p>

        <p>
            Talep etmiş olduğunuz
            <strong>{raporSayisi}</strong>
            adet Ante Mortem Muayene Raporu
            ekte PDF olarak gönderilmiştir.
        </p>

        <table style='border-collapse:collapse'>

            <tr>
                <td style='padding:4px'><b>Gönderim Tarihi :</b></td>
                <td style='padding:4px'>{DateTime.Now:dd.MM.yyyy HH:mm}</td>
            </tr>

            <tr>
                <td style='padding:4px'><b>Rapor Sayısı :</b></td>
                <td style='padding:4px'>{raporSayisi}</td>
            </tr>

        </table>

        <br/>

        <p>İyi çalışmalar dileriz.</p>

        <hr/>

        <b>TARSAN ET ÜRÜNLERİ</b>

        <br/>

        <small>
            Bu e-posta sistem tarafından otomatik oluşturulmuştur.
        </small>

    </div>";
        }

    }
}
