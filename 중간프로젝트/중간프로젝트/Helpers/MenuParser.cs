using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace SchoolmealAPI.Helpers
{
    /// <summary>
    /// 한 끼 메뉴 문자열을 음식 이름 목록으로 나눠주는 도우미.
    ///
    /// 학교마다 알레르기 번호를 붙이는 방식이 달라서 아래 모양을 전부 처리합니다.
    ///   "김치찌개 (5.9.13)"      괄호 + 점
    ///   "된장국(5,6,9)"           괄호 + 쉼표
    ///   "소불고기（5.6.13）"      전각 괄호
    ///   "치즈닭갈비*1.2.5.6."    끝에 점 있음
    ///   "치즈닭갈비1.2.5.6.13"   끝에 점 없음
    ///   "깍두기9" / "우유 2"      숫자 하나
    ///   "요구르트 2 ."            숫자·점 사이 공백
    ///   "등갈비013" / "하노이분짜0004" / "(05.06.013)"   앞에 0이 붙은 번호
    ///
    /// 방법 : 끝(또는 괄호 안)의 숫자 덩어리를 잡은 뒤,
    ///        숫자가 전부 0~19 이면 알레르기 번호로 보고 지우고, 하나라도 크면 이름의 일부로 남김.
    ///   "비타500", "에너지바20", "우유 200", "3분카레", "콜라 1.5L" → 그대로
    ///
    /// DB에 직접 넣은 "현미밥, 김치찌개" 같은 쉼표 구분 데이터도 처리합니다.
    /// </summary>
    public static class MenuParser
    {
        // 알레르기 번호 최댓값 (NEIS 기준 1~19)
        private const int MaxAllergyCode = 19;

        // 메뉴 사이 구분자 : <br>, <br/>, <br />, 줄바꿈, 쉼표 (단, 괄호 안 쉼표는 제외 → "(5,6,9)" 보호)
        private static readonly Regex SplitRegex =
            new Regex(@"<br\s*/?>|\r?\n|,(?![^()]*\))", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // 괄호 안이 숫자·점·쉼표·공백뿐인 것 : "(5.9.13)", "( 5 , 9 )", "(05.06.013)", "(0004)"
        private static readonly Regex ParenNumberRegex =
            new Regex(@"\(([\d\s.,]+)\)", RegexOptions.Compiled);

        // 맨 끝의 숫자 덩어리 : "013", "0004", "1.2.5.6.", "2 .", " 9"
        // (바로 앞이 숫자·점·쉼표가 아닌 글자일 때만 → "콜라 1.5L" 처럼 끝이 글자면 안 잡힘)
        private static readonly Regex TrailingNumberRegex =
            new Regex(@"(?<=[^\d.,\s])\s*[\d.,\s]*\d[\d.,\s]*$", RegexOptions.Compiled);

        // 숫자 하나씩 꺼내기
        private static readonly Regex DigitsRegex = new Regex(@"\d+", RegexOptions.Compiled);

        // NEIS가 붙이는 표시 기호 : * # @ + ★ ☆ ※ ⓢ ⓜ
        private static readonly Regex SymbolRegex =
            new Regex(@"[\*#@\+★☆※ⓢⓜ]", RegexOptions.Compiled);

        /// <summary>메뉴 문자열 → 음식 이름 리스트 (빈 값이면 빈 리스트)</summary>
        public static List<string> Parse(string? rawMenu)
        {
            if (string.IsNullOrWhiteSpace(rawMenu))
                return new List<string>();

            // "&amp;" 같은 HTML 문자 → "&"
            string text = WebUtility.HtmlDecode(rawMenu);

            return SplitRegex.Split(text)
                .Select(Clean)
                .Where(name => name.Length > 0)
                .ToList();
        }

        /// <summary>메뉴 문자열 → 한 줄에 하나씩 ("현미밥\n김치찌개\n...")</summary>
        public static string ToLines(string? rawMenu) => string.Join("\n", Parse(rawMenu));

        private static string Clean(string item)
        {
            string s = item.Replace('（', '(').Replace('）', ')');   // 전각 괄호 → 반각

            // 괄호 안 알레르기 번호 지우기 (숫자가 전부 0~19 일 때만)
            s = ParenNumberRegex.Replace(s, m => IsAllergyCodes(m.Groups[1].Value) ? "" : m.Value);

            s = SymbolRegex.Replace(s, "");          // 기호를 먼저 지워야 "닭갈비*1.2.5." 의 숫자가 끝으로 옴

            // 끝에 붙은 알레르기 번호 지우기 (숫자가 전부 0~19 일 때만)
            s = TrailingNumberRegex.Replace(s, m => IsAllergyCodes(m.Value) ? "" : m.Value);

            s = Regex.Replace(s, @"\s{2,}", " ");    // 공백 여러 개 → 하나
            return s.Trim();
        }

        /// <summary>"05.06.013" / "0004" / "1.2.5." → 숫자가 전부 0~19 면 true</summary>
        private static bool IsAllergyCodes(string text)
        {
            var numbers = DigitsRegex.Matches(text);
            if (numbers.Count == 0) return false;

            foreach (Match n in numbers)
            {
                // "0004" → 4, "013" → 13 (앞의 0은 무시). 너무 길면 숫자로 안 봄
                string digits = n.Value.TrimStart('0');
                if (digits.Length == 0) continue;                    // "000" → 0 → 통과
                if (digits.Length > 2 || int.Parse(digits) > MaxAllergyCode)
                    return false;
            }
            return true;
        }
    }
}
