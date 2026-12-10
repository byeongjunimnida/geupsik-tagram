using System.Globalization;
using System.Text;
using System.Text.Json;
using SchoolmealAPI.Helpers;
using SchoolmealAPI.Models;
using SchoolmealAPI.Repositories;

namespace SchoolmealAPI.Services
{
    /// <summary>
    /// AI 다음 달 식단 추천
    ///  1) DB 에서 지난 3개월 급식 읽기
    ///  2) MenuAnalyzer 로 좋아요·영양 분석
    ///  3) 분석 결과를 글로 정리해서 ChatGPT 에게 질문 (DB 데이터를 근거로 주는 RAG 방식)
    ///  4) AI 답(JSON)을 RecommendResponse 로 정리
    /// </summary>
    public class MenuRecommendService
    {
        private const int AnalyzeMonths = 3;
        private static readonly string[] WeekdayKo = { "일", "월", "화", "수", "목", "금", "토" };

        private const string SystemPrompt =
            "너는 한국 중·고등학교 영양사를 돕는 급식 식단 추천 도우미야. " +
            "실제 학교 급식에 나오는 현실적인 한국 메뉴 이름만 쓰고, " +
            "반드시 요청한 JSON 형식으로만, 한국어로 답해.";

        private static readonly JsonSerializerOptions JsonOptions =
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        private readonly FoodRepository _repository;
        private readonly OpenAiService _ai;

        public MenuRecommendService(IConfiguration configuration, OpenAiService ai)
        {
            _repository = new FoodRepository(configuration.GetConnectionString("DefaultConnection")!);
            _ai = ai;
        }

        /// <returns>분석할 지난 급식이 하나도 없으면 null</returns>
        public async Task<RecommendResponse?> RecommendAsync(string schoolName, int year, int month,
                                                             string mealType, int dayCount)
        {
            var target = new DateTime(year, month, 1);
            var from = target.AddMonths(-AnalyzeMonths);

            // ===== 1. 데이터 =====
            var rows = _repository.GetMealsForAnalysis(schoolName, from, target, mealType);
            if (rows.Count == 0) return null;

            // ===== 2. 분석 =====
            var stats = MenuAnalyzer.GetMenuStats(rows);

            // 좋아한 메뉴 : 평균 좋아요 높은 순 15개
            var liked = stats.Where(s => s.TotalLikes > 0)
                             .OrderByDescending(s => s.AvgLikes).ThenByDescending(s => s.Count)
                             .Take(15).ToList();

            // 반응 낮은 메뉴 : 2번 이상 나왔는데 평균 좋아요가 낮은 순 10개
            var likedNames = new HashSet<string>(liked.Select(s => s.Name));
            var low = stats.Where(s => s.Count >= 2 && !likedNames.Contains(s.Name))
                           .OrderBy(s => s.AvgLikes).ThenByDescending(s => s.Count)
                           .Take(10).ToList();

            var result = new RecommendResponse
            {
                SchoolName = schoolName,
                Year = year,
                Month = month,
                MealType = mealType,
                AnalyzedFrom = rows.Min(r => r.MealDate).ToString("yyyy-MM-dd"),
                AnalyzedTo = rows.Max(r => r.MealDate).ToString("yyyy-MM-dd"),
                MealCountAnalyzed = rows.Count,
                AverageCalories = MenuAnalyzer.GetAverageCalories(rows),
                LikedMenus = liked,
                LowMenus = low,
                Nutrition = MenuAnalyzer.GetNutritionAverages(rows),
                AiModel = _ai.Model
            };

            var dates = MenuAnalyzer.GetWeekdays(year, month, dayCount);

            // ===== 3·4. AI 질문 → 답 정리 (실패해도 분석 결과는 돌려줌) =====
            try
            {
                string json = await _ai.ChatJsonAsync(SystemPrompt, BuildPrompt(result, dates));
                var plan = JsonSerializer.Deserialize<AiPlan>(json, JsonOptions)
                           ?? throw new Exception("AI 답변이 비어 있어요.");

                result.Summary = plan.Summary ?? "";
                result.LikedPoints = plan.LikedPoints ?? new List<string>();
                result.ImprovePoints = plan.ImprovePoints ?? new List<string>();
                result.NutritionAdvice = plan.NutritionAdvice ?? "";

                // 날짜는 AI 말고 서버가 붙임 (AI가 날짜를 틀리는 경우가 있어서)
                var days = plan.Days ?? new List<AiDay>();
                for (int i = 0; i < dates.Count && i < days.Count; i++)
                {
                    var d = dates[i];
                    result.Days.Add(new RecommendDay
                    {
                        Date = d.ToString("yyyy-MM-dd"),
                        DateText = $"{d.Month}월 {d.Day}일 ({WeekdayKo[(int)d.DayOfWeek]})",
                        Menus = days[i].Menus ?? new List<string>(),
                        Reason = days[i].Reason ?? ""
                    });
                }
            }
            catch (JsonException)
            {
                result.AiError = "AI 가 형식에 맞지 않는 답을 줬어요. 다시 시도해 주세요.";
            }
            catch (Exception ex)
            {
                result.AiError = "AI 추천을 만들지 못했어요 : " + ex.Message;
            }

            return result;
        }

        /// <summary>분석 결과를 AI 가 읽을 질문 글로 만들기</summary>
        private static string BuildPrompt(RecommendResponse r, List<DateTime> dates)
        {
            var sb = new StringBuilder();

            sb.AppendLine($"[학교] {r.SchoolName} / [끼니] {r.MealType} / [추천할 달] {r.Year}년 {r.Month}월");
            sb.AppendLine($"[분석 자료] {r.AnalyzedFrom} ~ {r.AnalyzedTo} 급식 {r.MealCountAnalyzed}끼");
            sb.AppendLine();

            sb.AppendLine("## 학생들이 좋아한 메뉴 (메뉴: 나온 횟수, 나올 때 평균 좋아요)");
            if (r.LikedMenus.Count == 0) sb.AppendLine("- (아직 좋아요 데이터가 적음)");
            foreach (var s in r.LikedMenus) sb.AppendLine($"- {s.Name}: {s.Count}회, 평균 {s.AvgLikes}");
            sb.AppendLine();

            sb.AppendLine("## 반응이 낮았던 메뉴");
            if (r.LowMenus.Count == 0) sb.AppendLine("- (없음)");
            foreach (var s in r.LowMenus) sb.AppendLine($"- {s.Name}: {s.Count}회, 평균 {s.AvgLikes}");
            sb.AppendLine();

            sb.AppendLine("## 지금까지 한 끼 평균 영양");
            sb.AppendLine($"- 열량: {r.AverageCalories} kcal");
            foreach (var n in r.Nutrition) sb.AppendLine($"- {n.Name}: {n.Average}");
            sb.AppendLine();

            sb.AppendLine("## 식단을 만들 날짜");
            sb.AppendLine(string.Join(", ", dates.Select(d => $"{d:yyyy-MM-dd}({WeekdayKo[(int)d.DayOfWeek]})")));
            sb.AppendLine();

            sb.AppendLine("## 규칙");
            sb.AppendLine("1. 날짜마다 한 끼 식단을 만들어. 밥 1, 국·찌개 1, 주찬 1, 부찬 1~2, 김치 1 (모두 5~6개).");
            sb.AppendLine("2. 좋아한 메뉴를 우선 쓰되, 같은 주찬은 반복하지 말고 비슷한 계열의 새 메뉴도 섞어.");
            sb.AppendLine("3. 반응이 낮았던 메뉴는 빼거나 학생들이 좋아할 조리법으로 바꿔. (밥·김치·우유처럼 매일 나오는 건 제외하고 판단)");
            sb.AppendLine("4. 한 끼 열량은 지금 평균에서 크게 벗어나지 않게 하고, 영양이 한쪽으로 치우치지 않게 해.");
            sb.AppendLine("5. 메뉴 이름에 알레르기 번호나 기호를 붙이지 마.");
            sb.AppendLine();

            sb.AppendLine("## 답변 JSON 형식 (키 이름 그대로)");
            sb.AppendLine("{\"summary\": \"지난 급식 분석 요약 2~3문장\",");
            sb.AppendLine(" \"likedPoints\": [\"학생들이 좋아하는 경향 2~3개\"],");
            sb.AppendLine(" \"improvePoints\": [\"개선하면 좋을 점 2~3개\"],");
            sb.AppendLine(" \"nutritionAdvice\": \"영양 관점 조언 1~2문장\",");
            sb.AppendLine(" \"days\": [{\"menus\": [\"현미밥\", \"김치찌개\", \"돈까스\", \"양배추샐러드\", \"깍두기\"], \"reason\": \"이 날 식단을 고른 이유 한 문장\"}]}");
            sb.AppendLine($"days 배열은 위 날짜 순서대로 정확히 {dates.Count}개를 넣어.");

            return sb.ToString();
        }

        // ===== AI 답변(JSON)을 받을 그릇 =====
        private class AiPlan
        {
            public string? Summary { get; set; }
            public List<string>? LikedPoints { get; set; }
            public List<string>? ImprovePoints { get; set; }
            public string? NutritionAdvice { get; set; }
            public List<AiDay>? Days { get; set; }
        }

        private class AiDay
        {
            public List<string>? Menus { get; set; }
            public string? Reason { get; set; }
        }
    }
}
