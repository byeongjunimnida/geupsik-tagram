using System;
using System.Collections.Generic;

namespace 중간프로젝트_클라이언트
{
    // =====================================================================
    //  서버 API 응답과 똑같은 모양의 클래스들
    //  (나중에 서버 JSON 을 그대로 이 클래스로 받으면 됨)
    // =====================================================================

    /// <summary>사용자 정보  ←  서버 PersonResponse</summary>
    public class UserInfo
    {
        public string PersonId { get; set; } = "";
        public string Name { get; set; } = "";
        public string SchoolName { get; set; } = "";
        public int Type { get; set; }                     // 1:학생, 2:학부모, 3:영양사
        public string TypeName
        {
            get
            {
                switch (Type)
                {
                    case 1: return "학생";
                    case 2: return "학부모";
                    case 3: return "영양사";
                    default: return "기타";
                }
            }
        }
    }

    /// <summary>회원가입 입력값  →  서버 SignUpRequest</summary>
    public class SignUpData
    {
        public string PersonId { get; set; } = "";
        public string Password { get; set; } = "";
        public string Name { get; set; } = "";
        public string SchoolName { get; set; } = "";
        public int Type { get; set; } = 1;
    }

    /// <summary>한 끼 급식  ←  서버 FoodResponse / TopFoodResponse</summary>
    public class MealInfo
    {
        public int FoodId { get; set; }
        public DateTime MealDate { get; set; }
        public string MealType { get; set; } = "";       // 조식 / 중식 / 석식
        public string SchoolName { get; set; } = "";
        public string Calories { get; set; } = "";       // "812.3 Kcal"
        public List<string> MenuItems { get; set; } = new List<string>();
        public string MenuText => string.Join("\n", MenuItems);
        public int LikeCount { get; set; }
        public int Rank { get; set; }                    // TOP 3 에서만 사용
    }

    /// <summary>"이름 : 값" 한 줄  ←  서버 InfoItem (영양정보 / 원산지)</summary>
    public class InfoItem
    {
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";
        public string Unit { get; set; } = "";
        public bool IsDomestic => Value != null && Value.Contains("국내산");   // 원산지 강조용
    }

    /// <summary>한 끼 상세  ←  서버 FoodDetailResponse (GET /api/food/{foodId})</summary>
    public class FoodDetailInfo
    {
        public int FoodId { get; set; }
        public string SchoolName { get; set; } = "";
        public string MealType { get; set; } = "";
        public DateTime MealDate { get; set; }
        public int? MealCount { get; set; }
        public List<string> MenuItems { get; set; } = new List<string>();
        public string Calories { get; set; } = "";
        public List<InfoItem> Nutrition { get; set; } = new List<InfoItem>();
        public List<InfoItem> Origins { get; set; } = new List<InfoItem>();
        public int LikeCount { get; set; }
    }

    /// <summary>코멘트  ←  서버 CommentResponse</summary>
    public class CommentInfo
    {
        public int CommentId { get; set; }
        public int FoodId { get; set; }
        public string PersonId { get; set; } = "";
        public string Writer { get; set; } = "";
        public int Type { get; set; }
        public string Role { get; set; } = "";           // 학생 / 학부모 / 영양사
        public string Content { get; set; } = "";
        public DateTime? CreatedAt { get; set; }         // 서버 테이블에 시간 칸이 생기면 사용

        // 학교 전체 코멘트(영양사 화면)에서만 채워짐
        public DateTime? MealDate { get; set; }
        public string MealType { get; set; } = "";
    }

    /// <summary>한 달 좋아요 순위 한 줄  ←  서버 RankingResponse (GET /api/food/ranking)</summary>
    public class RankingInfo
    {
        public int Rank { get; set; }
        public int FoodId { get; set; }
        public DateTime MealDate { get; set; }
        public string MealType { get; set; } = "";
        public List<string> MenuItems { get; set; } = new List<string>();
        public int LikeCount { get; set; }
        public int CommentCount { get; set; }
    }

    // ================================================================
    //  AI 다음 달 식단 추천  ←  GET /api/recommend  (C# 서버 → Python AI 서버)
    // ================================================================

    /// <summary>메뉴 통계 한 개 (인기 / 반응 낮은 메뉴)</summary>
    public class MenuStatInfo
    {
        public string Name { get; set; } = "";
        public int Count { get; set; }
        public int TotalLikes { get; set; }
        public double AvgLikes { get; set; }

        // ----- 화면용 (RecommendWindow 에서 채움) -----
        public int Rank { get; set; }                      // 인기 순위 1, 2, 3 …
        public double BarWidth { get; set; }               // 인기 막대 길이

        public string CountText => $"♥{TotalLikes} / {Count}회";     // ♥4 / 1회
        public string CountOnlyText => $"{Count}회";                  // 반응 낮은 메뉴용
        public string Display => $"{Name}  ♥{TotalLikes} / {Count}회";
    }

    /// <summary>영양소 평균 한 개 (Name 예 : "탄수화물(g)")</summary>
    public class NutritionAvgInfo
    {
        public string Name { get; set; } = "";
        public double Average { get; set; }

        /// <summary>"탄수화물(g)" → "탄수화물"</summary>
        public string Label
        {
            get
            {
                int i = (Name ?? "").IndexOf('(');
                return i > 0 ? Name.Substring(0, i) : Name;
            }
        }

        /// <summary>"탄수화물(g)" → "g"</summary>
        public string Unit
        {
            get
            {
                string n = Name ?? "";
                int s = n.IndexOf('(');
                int e = n.LastIndexOf(')');
                return (s >= 0 && e > s) ? n.Substring(s + 1, e - s - 1) : "";
            }
        }

        public string ValueText => Average.ToString("#,0.#");
        public string Display => $"{Name} {Average:0.#}";
    }

    /// <summary>AI 추천 하루 식단</summary>
    public class RecommendDayInfo
    {
        private static readonly string[] DayNames = { "일요일", "월요일", "화요일", "수요일", "목요일", "금요일", "토요일" };

        public string Date { get; set; } = "";             // 2026-12-01
        public string DateText { get; set; } = "";         // 12월 1일 (화)
        public List<string> Menus { get; set; } = new List<string>();
        public string Reason { get; set; } = "";

        public string MenuText => string.Join(" · ", Menus ?? new List<string>());

        private DateTime? Parsed
        {
            get
            {
                DateTime d;
                return DateTime.TryParseExact(Date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                              System.Globalization.DateTimeStyles.None, out d)
                    ? d : (DateTime?)null;
            }
        }

        /// <summary>"12/1"</summary>
        public string ShortDate => Parsed.HasValue ? $"{Parsed.Value.Month}/{Parsed.Value.Day}" : DateText;

        /// <summary>"화요일"</summary>
        public string DayName => Parsed.HasValue ? DayNames[(int)Parsed.Value.DayOfWeek] : "";
    }

    /// <summary>AI 다음 달 식단 추천 결과</summary>
    public class RecommendInfo
    {
        public string SchoolName { get; set; } = "";
        public int Year { get; set; }
        public int Month { get; set; }
        public string MealType { get; set; } = "";
        public string AnalyzedFrom { get; set; } = "";
        public string AnalyzedTo { get; set; } = "";
        public int MealCountAnalyzed { get; set; }
        public double AverageCalories { get; set; }
        public List<MenuStatInfo> LikedMenus { get; set; } = new List<MenuStatInfo>();
        public List<MenuStatInfo> LowMenus { get; set; } = new List<MenuStatInfo>();
        public List<NutritionAvgInfo> Nutrition { get; set; } = new List<NutritionAvgInfo>();
        public string Summary { get; set; } = "";
        public List<string> LikedPoints { get; set; } = new List<string>();
        public List<string> ImprovePoints { get; set; } = new List<string>();
        public string NutritionAdvice { get; set; } = "";
        public List<RecommendDayInfo> Days { get; set; } = new List<RecommendDayInfo>();
        public string AiModel { get; set; } = "";
        public string AiError { get; set; }                  // AI 실패 이유 (null 이면 성공)
    }

    /// <summary>선택한 급식(일별) 코멘트 GPT 요약 분석 결과  ←  서버 CommentSummaryResponse</summary>
    public class CommentSummaryInfo
    {
        public int FoodId { get; set; }
        public DateTime MealDate { get; set; }
        public string MealType { get; set; } = "";
        public List<string> MenuItems { get; set; } = new List<string>();
        public int CommentCount { get; set; }
        public string Summary { get; set; } = "";
        public string Sentiment { get; set; } = "";
        public List<string> PositivePoints { get; set; } = new List<string>();
        public List<string> ImprovementPoints { get; set; } = new List<string>();
        public List<string> Keywords { get; set; } = new List<string>();
        public DateTime AnalyzedAt { get; set; }
    }
}
