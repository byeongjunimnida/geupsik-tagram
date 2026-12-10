namespace SchoolmealAPI.Models
{
    // =====================================================================
    //  AI 다음 달 식단 추천 관련 모델
    //   GET /api/recommend  →  RecommendResponse
    // =====================================================================

    /// <summary>AI 분석용 급식 한 끼 (DB에서 읽은 그대로)</summary>
    public class MealAnalysisRow
    {
        public DateTime MealDate { get; set; }
        public string FoodName { get; set; } = "";
        public string Calories { get; set; } = "";
        public string NutritionInfo { get; set; } = "";
        public int LikeCount { get; set; }
    }

    /// <summary>메뉴 하나의 통계 (돈까스 : 3번 나옴, 좋아요 합 12, 나올 때 평균 4)</summary>
    public class MenuStat
    {
        public string Name { get; set; } = "";
        public int Count { get; set; }
        public int TotalLikes { get; set; }
        public double AvgLikes { get; set; }
    }

    /// <summary>영양소 한 끼 평균 (이름에 단위 포함 : "탄수화물(g)")</summary>
    public class NutritionAvg
    {
        public string Name { get; set; } = "";
        public double Average { get; set; }
    }

    /// <summary>AI가 추천한 하루 식단</summary>
    public class RecommendDay
    {
        public string Date { get; set; } = "";        // "2026-12-01"
        public string DateText { get; set; } = "";    // "12월 1일 (화)"
        public List<string> Menus { get; set; } = new();
        public string Reason { get; set; } = "";
    }

    /// <summary>[GET] /api/recommend 응답</summary>
    public class RecommendResponse
    {
        public string SchoolName { get; set; } = "";
        public int Year { get; set; }
        public int Month { get; set; }
        public string MealType { get; set; } = "";

        // ----- 분석 결과 (C# 계산) -----
        public string AnalyzedFrom { get; set; } = "";
        public string AnalyzedTo { get; set; } = "";
        public int MealCountAnalyzed { get; set; }
        public double AverageCalories { get; set; }
        public List<MenuStat> LikedMenus { get; set; } = new();
        public List<MenuStat> LowMenus { get; set; } = new();
        public List<NutritionAvg> Nutrition { get; set; } = new();

        // ----- AI 답변 -----
        public string Summary { get; set; } = "";
        public List<string> LikedPoints { get; set; } = new();
        public List<string> ImprovePoints { get; set; } = new();
        public string NutritionAdvice { get; set; } = "";
        public List<RecommendDay> Days { get; set; } = new();

        public string AiModel { get; set; } = "";
        public string? AiError { get; set; }          // AI 실패 이유 (null 이면 성공, 분석 결과는 그대로 내려감)
    }
}
