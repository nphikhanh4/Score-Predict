using Microsoft.AspNetCore.Mvc;
using StudentScorePredictorApi.Models;
using StudentScorePredictorApi.Services;
using System.Threading.Tasks;

namespace StudentScorePredictorApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PredictController : ControllerBase
{
    private readonly LightGbmNativePredictor _predictor;

    public PredictController(LightGbmNativePredictor predictor)
    {
        _predictor = predictor ?? throw new ArgumentNullException(nameof(predictor));
    }

    /// <summary>
    /// Dự đoán tình trạng học tập dựa trên các điểm số và đặc trưng
    /// </summary>
    /// <param name="input">Dữ liệu đầu vào (pre_avg, history, S1 đến S8, avg10)</param>
    /// <returns>Kết quả dự đoán: label, status, và xác suất từng lớp</returns>
    /// <response code="200">Dự đoán thành công</response>
    /// <response code="400">Dữ liệu đầu vào không hợp lệ hoặc lỗi xử lý</response>
    [HttpPost]
    [ProducesResponseType(typeof(PredictionOutput), 200)]
    [ProducesResponseType(typeof(object), 400)]
    public ActionResult<PredictionOutput> Predict([FromBody] PredictionInput input)
    {
        if (input == null)
        {
            return BadRequest(new { error = "Dữ liệu đầu vào không được để trống" });
        }

        try
        {
            var result = _predictor.Predict(input);
            return Ok(result);
        }
        catch (Exception ex)
        {
            // Log lỗi nếu cần (có thể thêm ILogger sau)
            return BadRequest(new { error = $"Lỗi khi dự đoán: {ex.Message}" });
        }
    }

    /// <summary>
    /// Endpoint test đơn giản để kiểm tra API hoạt động
    /// </summary>
    [HttpGet("test")]
    public IActionResult Test()
    {
        return Ok(new { message = "API Dự đoán điểm học sinh đang hoạt động" });
    }

    /// <summary>
    /// Dự đoán tình trạng học tập dựa trên học kỳ (Stage 2 - Có avg10)
    /// Tự động xác thực số kỳ trước dựa trên học kỳ hiện tại
    /// </summary>
    /// <param name="request">Request chứa currentSemester, pre_avg, history, semesterGPAs[], avg10</param>
    /// <returns>Kết quả dự đoán với thông điệp khuyến nghị</returns>
    /// <response code="200">Dự đoán thành công</response>
    /// <response code="400">Dữ liệu đầu vào không hợp lệ hoặc lỗi xử lý</response>
    [HttpPost("semester")]
    [ProducesResponseType(typeof(SemesterPredictionResponse), 200)]
    [ProducesResponseType(typeof(object), 400)]
    public ActionResult<SemesterPredictionResponse> PredictBySemester([FromBody] SemesterPredictionRequest request)
    {
        if (request == null)
        {
            return BadRequest(new { error = "Dữ liệu đầu vào không được để trống" });
        }

        try
        {
            var result = _predictor.PredictWithSemester(request);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = $"Lỗi khi dự đoán: {ex.Message}" });
        }
    }
}