using System.Net.Http.Headers;
using System.Text.Json;

namespace SchoolmealAPI.Services
{
    /// <summary>
    /// AI(LLM) 호출 담당 — OpenAI 형식(chat/completions)을 쓰는 서버면 어디든 사용 가능.
    ///  - 학교 AI 서버 (가상 키) : BaseUrl = https://aikey.wsu.ac.kr
    ///  - OpenAI 직접            : BaseUrl = https://api.openai.com
    ///
    /// 설정은 appsettings.json 의 "OpenAI" 항목 (GitHub 에 안 올라가는 파일)
    ///   "OpenAI": { "BaseUrl": "...", "ApiKey": "가상 키", "Model": "모델 이름" }
    /// </summary>
    public class OpenAiService
    {
        private readonly HttpClient _http;
        public string Model { get; }

        public OpenAiService(HttpClient http, IConfiguration configuration)
        {
            _http = http;

            // "https://aikey.wsu.ac.kr" → "https://aikey.wsu.ac.kr/v1/"  (끝의 공백·슬래시 정리)
            string baseUrl = (configuration["OpenAI:BaseUrl"] ?? "https://api.openai.com").Trim().TrimEnd('/');
            if (!baseUrl.EndsWith("/v1")) baseUrl += "/v1";
            _http.BaseAddress = new Uri(baseUrl + "/");

            string apiKey = (configuration["OpenAI:ApiKey"] ?? "").Trim();
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            Model = (configuration["OpenAI:Model"] ?? "").Trim();
        }

        /// <summary>질문을 보내고, AI 가 쓴 답변 중 JSON 부분만 돌려줌</summary>
        public async Task<string> ChatJsonAsync(string systemPrompt, string userPrompt)
        {
            if (_http.DefaultRequestHeaders.Authorization?.Parameter is not { Length: > 0 })
                throw new Exception("AI 키가 없어요. appsettings.json 의 OpenAI:ApiKey 를 확인해 주세요.");
            if (Model.Length == 0)
                throw new Exception("AI 모델 이름이 없어요. appsettings.json 의 OpenAI:Model 을 확인해 주세요.");

            // 1차 : JSON 모드로 요청
            var (ok, status, text) = await PostAsync(systemPrompt, userPrompt, jsonMode: true);

            // 학교 서버의 모델이 JSON 모드를 지원 안 하면 → JSON 모드 빼고 한 번 더
            if (!ok && status == 400 && text.Contains("response_format"))
                (ok, status, text) = await PostAsync(systemPrompt, userPrompt, jsonMode: false);

            if (!ok)
                throw new Exception($"AI 서버 오류 ({status}) : {ReadErrorMessage(text)}");

            using var doc = JsonDocument.Parse(text);
            string content = doc.RootElement
                                .GetProperty("choices")[0]
                                .GetProperty("message")
                                .GetProperty("content")
                                .GetString() ?? "";

            return ExtractJson(content);
        }

        private async Task<(bool ok, int status, string text)> PostAsync(string systemPrompt, string userPrompt, bool jsonMode)
        {
            var body = new Dictionary<string, object>
            {
                ["model"] = Model,
                ["messages"] = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user",   content = userPrompt }
                }
            };
            if (jsonMode)
                body["response_format"] = new { type = "json_object" };   // 답을 반드시 JSON 으로

            try
            {
                var res = await _http.PostAsJsonAsync("chat/completions", body);
                string text = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, (int)res.StatusCode, text);
            }
            catch (HttpRequestException ex)
            {
                throw new Exception("AI 서버에 연결할 수 없어요. 인터넷(또는 학교망) 연결과 BaseUrl 을 확인해 주세요. (" + ex.Message + ")");
            }
            catch (TaskCanceledException)
            {
                throw new Exception("AI 응답 시간이 너무 오래 걸려요. 잠시 후 다시 시도해 주세요.");
            }
        }

        /// <summary>오류 응답 { "error": { "message": "..." } } 에서 메시지 꺼내기</summary>
        private static string ReadErrorMessage(string text)
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.TryGetProperty("error", out var err))
                {
                    if (err.ValueKind == JsonValueKind.String) return err.GetString() ?? text;
                    if (err.TryGetProperty("message", out var m)) return m.GetString() ?? text;
                }
            }
            catch (JsonException) { }
            return text.Length > 300 ? text.Substring(0, 300) + "…" : text;
        }

        /// <summary>"```json { ... } ```" 처럼 앞뒤에 글이 붙어 와도 { ... } 부분만 꺼냄</summary>
        private static string ExtractJson(string content)
        {
            int start = content.IndexOf('{');
            int end = content.LastIndexOf('}');
            return (start >= 0 && end > start) ? content.Substring(start, end - start + 1) : content;
        }
    }
}
