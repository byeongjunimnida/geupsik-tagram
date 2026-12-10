using System;
using System.Collections.Generic;

namespace SchoolmealAPI.Models
{
    /// <summary>[GET] /api/comment/{foodId}/summary — 선택한 급식(일별) 코멘트 GPT 요약 분석 결과</summary>
    public class CommentSummaryResponse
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
        public DateTime AnalyzedAt { get; set; } = DateTime.Now;
    }
}
