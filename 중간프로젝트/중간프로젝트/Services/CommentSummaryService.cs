using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SchoolmealAPI.Models;

namespace SchoolmealAPI.Services
{
    /// <summary>
    /// OpenAI GPT API를 호출하여 특정 급식(일별)의 코멘트들을 요약·분석하는 서비스.
    /// appsettings.json 의 "OpenAi:ApiKey" 와 "OpenAi:Model"(기본값 gpt-4o-mini) 을 사용합니다.
    /// </summary>
    public class CommentSummaryService
    {
        private readonly HttpClient _http;
        private readonly string _endpoint;
        private readonly string _apiKey;
        private readonly string _model;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public CommentSummaryService(HttpClient http, IConfiguration configuration)
        {
            _http = http;
            string baseUrl = string.IsNullOrWhiteSpace(configuration["OpenAi:BaseUrl"])
                ? "https://api.openai.com/v1"
                : configuration["OpenAi:BaseUrl"]!.Trim().TrimEnd('/');
            _endpoint = baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
                ? baseUrl
                : baseUrl + "/chat/completions";
            _apiKey = (configuration["OpenAi:ApiKey"] ?? "").Trim();
            _model = string.IsNullOrWhiteSpace(configuration["OpenAi:Model"])
                ? "gpt-4o-mini"
                : configuration["OpenAi:Model"]!.Trim();
        }

        public async Task<CommentSummaryResponse> SummarizeAsync(FoodDetailResponse food, List<CommentResponse> comments)
        {
            if (string.IsNullOrWhiteSpace(_apiKey) || _apiKey == "OPENAI_API_키")
            {
                throw new InvalidOperationException(
                    "OpenAI API 키가 설정되지 않았습니다. 서버의 appsettings.json에서 OpenAi:ApiKey를 입력해 주세요.");
            }

            if (comments == null || comments.Count == 0)
            {
                throw new InvalidOperationException("요약할 코멘트가 없습니다.");
            }

            string userPrompt = BuildPrompt(food, comments);

            var payload = new
            {
                model = _model,
                temperature = 0.3,
                response_format = new { type = "json_object" },
                messages = new object[]
                {
                    new
                    {
                        role = "system",
                        content =
                            "당신은 학교 급식 영양사를 돕는 급식 피드백 분석 전문가입니다. " +
                            "주어진 날짜의 급식 메뉴와 학생·학부모 코멘트를 분석하여 반드시 아래 JSON 형식으로만 한국어 응답을 작성하세요. " +
                            "코멘트에 없는 내용은 추측하거나 지어내지 마세요.\n" +
                            "{\n" +
                            "  \"summary\": \"전체 반응을 2~3문장으로 핵심 요약\",\n" +
                            "  \"sentiment\": \"긍정적 / 보통 / 부정적 / 혼재 중 하나와 짧은 근거 (예: 긍정적 (맛과 구성에 만족))\",\n" +
                            "  \"positivePoints\": [\"좋았던 점 1\", \"좋았던 점 2\"],\n" +
                            "  \"improvementPoints\": [\"개선 또는 건의 사항 1\", \"개선 또는 건의 사항 2\"],\n" +
                            "  \"keywords\": [\"핵심키워드1\", \"핵심키워드2\", \"핵심키워드3\"]\n" +
                            "}\n" +
                            "positivePoints와 improvementPoints는 각각 최대 3개, 해당 의견이 없으면 빈 배열([])로 반환하세요. " +
                            "keywords는 3~5개의 짧은 명사/표현으로 작성하세요."
                    },
                    new
                    {
                        role = "user",
                        content = userPrompt
                    }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            request.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request);
            }
            catch (TaskCanceledException)
            {
                throw new InvalidOperationException("OpenAI 응답 시간이 초과되었습니다. 잠시 후 다시 시도해 주세요.");
            }

            string rawBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                string detail = TryExtractOpenAiError(rawBody);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    throw new InvalidOperationException("OpenAI API 키가 올바르지 않습니다. appsettings.json의 OpenAi:ApiKey를 확인해 주세요.");
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    throw new InvalidOperationException("OpenAI API 호출 한도 또는 잔액을 초과했습니다. 잠시 후 다시 시도하거나 결제 상태를 확인해 주세요.");

                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(detail)
                        ? $"OpenAI API 호출에 실패했습니다. (HTTP {(int)response.StatusCode})"
                        : $"OpenAI API 오류: {detail}");
            }

            string contentText = ExtractAssistantContent(rawBody);
            GptSummaryPayload? parsed = ParseSummaryJson(contentText);

            return new CommentSummaryResponse
            {
                FoodId = food.FoodId,
                MealDate = food.MealDate,
                MealType = food.MealType,
                MenuItems = food.MenuItems ?? new List<string>(),
                CommentCount = comments.Count,
                Summary = string.IsNullOrWhiteSpace(parsed?.Summary)
                    ? contentText.Trim()
                    : parsed.Summary.Trim(),
                Sentiment = string.IsNullOrWhiteSpace(parsed?.Sentiment)
                    ? "분석 완료"
                    : parsed.Sentiment.Trim(),
                PositivePoints = CleanList(parsed?.PositivePoints),
                ImprovementPoints = CleanList(parsed?.ImprovementPoints),
                Keywords = CleanList(parsed?.Keywords),
                AnalyzedAt = DateTime.Now
            };
        }

        private static string BuildPrompt(FoodDetailResponse food, List<CommentResponse> comments)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"학교: {food.SchoolName}");
            sb.AppendLine($"급식 일자: {food.MealDate:yyyy년 M월 d일} ({food.MealType})");
            if (food.MenuItems != null && food.MenuItems.Count > 0)
                sb.AppendLine($"메뉴: {string.Join(", ", food.MenuItems)}");

            sb.AppendLine($"총 코멘트 수: {comments.Count}건");
            sb.AppendLine();
            sb.AppendLine("[코멘트 목록]");

            // 너무 많은 댓글이 몰릴 경우 토큰 한도를 넘지 않도록 최신 150건까지 포함
            int index = 1;
            foreach (var c in comments.Take(150))
            {
                string role = string.IsNullOrWhiteSpace(c.Role) ? "작성자" : c.Role;
                string text = (c.Content ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                if (string.IsNullOrEmpty(text)) continue;
                sb.AppendLine($"{index++}. [{role}] {text}");
            }

            return sb.ToString();
        }

        private static string ExtractAssistantContent(string rawBody)
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0)
            {
                var first = choices[0];
                if (first.TryGetProperty("message", out var msg) &&
                    msg.TryGetProperty("content", out var content))
                {
                    return content.GetString() ?? "";
                }
            }
            throw new InvalidOperationException("OpenAI 응답에서 요약 내용을 찾을 수 없습니다.");
        }

        private static GptSummaryPayload? ParseSummaryJson(string contentText)
        {
            if (string.IsNullOrWhiteSpace(contentText)) return null;

            string trimmed = contentText.Trim();
            if (trimmed.StartsWith("```"))
            {
                int firstNewline = trimmed.IndexOf('\n');
                int lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
                if (firstNewline >= 0 && lastFence > firstNewline)
                    trimmed = trimmed.Substring(firstNewline + 1, lastFence - firstNewline - 1).Trim();
            }

            try
            {
                return JsonSerializer.Deserialize<GptSummaryPayload>(trimmed, JsonOptions);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string TryExtractOpenAiError(string rawBody)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                if (doc.RootElement.TryGetProperty("error", out var err) &&
                    err.TryGetProperty("message", out var msg))
                {
                    return msg.GetString() ?? "";
                }
            }
            catch
            {
                // ignore parse failures
            }
            return "";
        }

        private static List<string> CleanList(List<string>? items)
        {
            if (items == null) return new List<string>();
            return items
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct()
                .ToList();
        }

        private class GptSummaryPayload
        {
            public string? Summary { get; set; }
            public string? Sentiment { get; set; }
            public List<string>? PositivePoints { get; set; }
            public List<string>? ImprovementPoints { get; set; }
            public List<string>? Keywords { get; set; }
        }
    }
}