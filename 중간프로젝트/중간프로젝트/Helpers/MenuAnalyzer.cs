using System.Globalization;
using System.Text.RegularExpressions;
using SchoolmealAPI.Models;

namespace SchoolmealAPI.Helpers
{
    /// <summary>
    /// 지난 급식 데이터 분석 (AI 에게 넘길 근거 자료 만들기) — AI 아님, 단순 계산
    ///  - 메뉴별 : 나온 횟수 / 받은 좋아요 / 나올 때 평균 좋아요
    ///  - 영양   : 영양소별 한 끼 평균, 평균 칼로리
    /// </summary>
    public static class MenuAnalyzer
    {
        private static readonly Regex NumberRegex = new Regex(@"\d+(?:\.\d+)?", RegexOptions.Compiled);

        /// <summary>"812.3 Kcal" → 812.3 (숫자가 없으면 null)</summary>
        public static double? ToNumber(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var m = NumberRegex.Match(text);
            return m.Success ? double.Parse(m.Value, CultureInfo.InvariantCulture) : null;
        }

        /// <summary>
        /// 메뉴별 통계.
        /// 좋아요는 '한 끼'에 눌리므로, 그 끼니에 들어 있던 메뉴들이 좋아요를 나눠 갖는다고 봄.
        /// (돈까스가 들어간 날마다 좋아요가 많았다면 → 돈까스 평균 점수가 높아짐)
        /// </summary>
        public static List<MenuStat> GetMenuStats(List<MealAnalysisRow> rows)
        {
            var dict = new Dictionary<string, MenuStat>();
            foreach (var row in rows)
            {
                // Distinct : 한 끼에 같은 메뉴가 두 번 있어도 한 번만
                foreach (var name in MenuParser.Parse(row.FoodName).Distinct())
                {
                    if (!dict.TryGetValue(name, out var stat))
                    {
                        stat = new MenuStat { Name = name };
                        dict[name] = stat;
                    }
                    stat.Count++;
                    stat.TotalLikes += row.LikeCount;
                }
            }

            foreach (var s in dict.Values)
                s.AvgLikes = Math.Round((double)s.TotalLikes / s.Count, 2);

            return dict.Values.ToList();
        }

        /// <summary>영양소별 한 끼 평균 ("탄수화물(g)" 105.6, "단백질(g)" 34.2 …)</summary>
        public static List<NutritionAvg> GetNutritionAverages(List<MealAnalysisRow> rows)
        {
            var sums = new Dictionary<string, double>();
            var counts = new Dictionary<string, int>();

            foreach (var row in rows)
            {
                foreach (var item in InfoParser.Parse(row.NutritionInfo, extractUnit: true))
                {
                    var value = ToNumber(item.Value);
                    if (value == null) continue;

                    string name = item.Unit.Length > 0 ? $"{item.Name}({item.Unit})" : item.Name;
                    sums[name] = sums.GetValueOrDefault(name) + value.Value;
                    counts[name] = counts.GetValueOrDefault(name) + 1;
                }
            }

            return sums.Select(kv => new NutritionAvg
            {
                Name = kv.Key,
                Average = Math.Round(kv.Value / counts[kv.Key], 1)
            }).ToList();
        }

        /// <summary>평균 칼로리 (칼로리 정보가 없으면 0)</summary>
        public static double GetAverageCalories(List<MealAnalysisRow> rows)
        {
            var values = rows.Select(r => ToNumber(r.Calories))
                             .Where(v => v.HasValue)
                             .Select(v => v!.Value)
                             .ToList();
            return values.Count == 0 ? 0 : Math.Round(values.Average(), 1);
        }

        /// <summary>그 달의 평일(월~금) 날짜를 앞에서부터 count 개 (공휴일은 고려 안 함)</summary>
        public static List<DateTime> GetWeekdays(int year, int month, int count)
        {
            var list = new List<DateTime>();
            var d = new DateTime(year, month, 1);
            while (d.Month == month && list.Count < count)
            {
                if (d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday)
                    list.Add(d);
                d = d.AddDays(1);
            }
            return list;
        }
    }
}
