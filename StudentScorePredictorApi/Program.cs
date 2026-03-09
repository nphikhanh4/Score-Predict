using Microsoft.OpenApi.Models;
using StudentScorePredictorApi.Services;

var builder = WebApplication.CreateBuilder(args);

// Thêm controllers (cho PredictController)
builder.Services.AddControllers();

// Thêm Swagger UI (Swashbuckle)
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Student Score Predictor API",
        Version = "v1",
        Description = "API dự đoán tình trạng học tập (Normal/Warning/Dismissal) dựa trên model LightGBM",
        Contact = new OpenApiContact
        {
            Name = "khanh",
            Email = "your.email@example.com" // thay nếu muốn
        }
    });
});

// Đăng ký service predictor (native với lightgbm.dll)
builder.Services.AddSingleton<LightGbmNativePredictor>();

// Thêm CORS để cho phép frontend gọi API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", builder =>
    {
        builder.AllowAnyOrigin()
               .AllowAnyMethod()
               .AllowAnyHeader();
    });
});

var app = builder.Build();

// Bật Swagger UI trong môi trường Development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Student Score Predictor API v1");
        options.RoutePrefix = string.Empty;  // Swagger UI sẽ hiển thị ở root: http://localhost:<port>/
    });
}

app.UseHttpsRedirection();

// Sử dụng CORS
app.UseCors("AllowAll");

app.UseAuthorization();

app.MapControllers();

app.Run();