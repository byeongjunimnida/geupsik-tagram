using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SchoolmealAPI.Services;

namespace SchoolmealAPI.Controllers
{
    /// <summary>
    /// AI 다음 달 식단 추천 (영양사 화면)
    ///  지난 3개월 급식의 좋아요·영양을 분석하고, 그 결과를 근거로 ChatGPT 에게 다음 달 식단을 받음
    ///  실제 처리는 MenuRecommendService 가 담당
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class RecommendController : ControllerBase
    {
        private static readonly string[] MealTypes = { "조식", "중식", "석식" };
        private readonly MenuRecommendService _service;

        public RecommendController(MenuRecommendService service)
        {
            _service = service;
        }

        // [GET] /api/recommend?schoolName=가수원중학교&year=2026&month=12&mealType=중식&days=5
        //   → 지난 3개월 좋아요·영양 분석 + AI 추천 식단
        //   year/month 생략 시 다음 달, mealType 생략 시 중식, days 는 1~10 (기본 5)
        //   AI 가 실패해도 분석 결과는 200 으로 내려가고, 실패 이유는 aiError 에 담김
        [HttpGet]
        public async Task<IActionResult> Recommend([FromQuery, BindRequired] string schoolName,
                                                   [FromQuery] int year, [FromQuery] int month,
                                                   [FromQuery] string? mealType,
                                                   [FromQuery] int days = 5)
        {
            try
            {
                if (year == 0 || month == 0)
                {
                    var next = DateTime.Today.AddMonths(1);
                    year = next.Year;
                    month = next.Month;
                }
                if (month < 1 || month > 12) return BadRequest(new { message = "month는 1~12 사이여야 합니다." });

                string meal = string.IsNullOrWhiteSpace(mealType) ? "중식" : mealType.Trim();
                if (!MealTypes.Contains(meal))
                    return BadRequest(new { message = "mealType은 조식, 중식, 석식 중 하나여야 합니다." });

                if (days < 1 || days > 10) days = 5;

                var result = await _service.RecommendAsync(schoolName.Trim(), year, month, meal, days);
                if (result == null)
                    return BadRequest(new { message = "분석할 지난 급식이 없어요. 달력에서 지난 달들을 먼저 열어 급식을 불러와 주세요." });

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "AI 추천 중 오류가 발생했습니다.", error = ex.Message });
            }
        }
    }
}
