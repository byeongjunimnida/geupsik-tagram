using SchoolmealAPI.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// [NEW] NEIS 연동
builder.Services.AddHttpClient<NeisService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<NeisImportService>();

// [NEW] AI 다음 달 식단 추천 (ChatGPT 호출 + 분석)
builder.Services.AddHttpClient<OpenAiService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(3);
});
builder.Services.AddScoped<MenuRecommendService>();

// [NEW] OpenAI GPT 코멘트 요약 분석 연동
builder.Services.AddHttpClient<CommentSummaryService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
