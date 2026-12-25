using ECommerceAI.DataAccess;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Repositories.Implementations;
using ECommerceAI.Services.Interfaces;
using ECommerceAI.Services.Implementations;
using ECommerceAI.Services;
using ECommerceAI.Services.Auth;
using ECommerceAI.Repositories; 




// Nạp bí mật từ backend/.env (MONGODB_URI, EmailSettings__SmtpPassword, Groq__ApiKey...) trước khi tạo builder,
// để chúng đi vào cấu hình như biến môi trường bình thường. Xem backend/.env.example.
DotEnv.Load();

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Đăng nhập bằng JWT (bắt buộc có Jwt__Secret)
builder.AddJwtAuth();

// Add Memory Cache cho OTP và caching
builder.Services.AddMemoryCache();

// Add HttpClient (dùng để gọi TheCatAPI/TheDogAPI khi import thêm giống loài)
builder.Services.AddHttpClient();

// Add Response Caching
builder.Services.AddResponseCaching();

// Add MongoDB context
builder.Services.AddSingleton<MongoContext>();

// Add Repositories
builder.Services.AddScoped<ICatRepo, CatRepo>();
builder.Services.AddScoped<IDogRepo, DogRepo>();
builder.Services.AddScoped<IUserRepo, UserRepo>();
builder.Services.AddScoped<IProductRepo, ProductRepo>();
builder.Services.AddScoped<IAddressRepo, AddressRepo>();
builder.Services.AddScoped<ICartRepo, CartRepo>();
builder.Services.AddScoped<IOrderRepo, OrderRepo>();
builder.Services.AddScoped<IPaymentRepo, PaymentRepo>();
builder.Services.AddScoped<IShippingRepo, ShippingRepo>();
builder.Services.AddScoped<ICouponRepo, CouponRepo>();
builder.Services.AddScoped<IInventoryRepo, InventoryRepo>();
builder.Services.AddScoped<INotificationRepo, NotificationRepo>();
builder.Services.AddScoped<ISettingsRepo, SettingsRepo>();
builder.Services.AddScoped<IPetCareRepo, PetCareRepo>();
builder.Services.AddScoped<PetCareSeedService>();
builder.Services.AddScoped<EngagementSeedService>();
builder.Services.AddScoped<ICustomerSegmentService, CustomerSegmentService>();
// Sự kiện, chăm sóc định kỳ, blog, yêu thích, điểm thưởng
builder.Services.AddScoped<IEventRepo, EventRepo>();
builder.Services.AddScoped<ICareFollowupRepo, CareFollowupRepo>();
builder.Services.AddScoped<IBlogRepo, BlogRepo>();
builder.Services.AddScoped<IWishlistRepo, WishlistRepo>();
builder.Services.AddScoped<ILoyaltyRepo, LoyaltyRepo>();

// Add Services
builder.Services.AddSingleton<IImageCompressionService, ImageCompressionService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IPersonalizationService, PersonalizationService>();
builder.Services.AddScoped<IEngagementService, EngagementService>();
builder.Services.AddScoped<ILoyaltyService, LoyaltyService>();
// Việc chạy nền mỗi giờ: gửi sự kiện đúng giờ, nhắc lịch chăm sóc, sinh nhật thú cưng, cảnh báo yêu thích
builder.Services.AddHostedService<EngagementWorker>();
// Luồng đổi trạng thái đơn hàng dùng chung cho admin / shipper / khách / webhook
builder.Services.AddScoped<IOrderWorkflowService, OrderWorkflowService>();
// Cổng thanh toán MoMo (mặc định là môi trường test). MoMo khuyến nghị timeout >= 30s
builder.Services.AddHttpClient<IMoMoService, MoMoService>(c => c.Timeout = TimeSpan.FromSeconds(35));
builder.Services.AddSingleton<IOTPCacheService, OTPCacheService>();
builder.Services.AddScoped<ImportPetsDataService>();
// Trợ lý thú y AI (Groq). Key: user-secrets "Groq:ApiKey" khi chạy local, biến môi trường Groq__ApiKey khi deploy.
builder.Services.AddHttpClient<IVetAiService, GroqVetAiService>(c => c.Timeout = TimeSpan.FromSeconds(60));

// Configure CORS
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
var isDevelopment = builder.Environment.IsDevelopment();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            // Use configured origins if available
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
        else
        {
            // Allow all origins in production if no specific origins configured
            policy.AllowAnyOrigin()
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
    });
});

var app = builder.Build();

// Import pets data if needed
using (var scope = app.Services.CreateScope())
{
    var importService = scope.ServiceProvider.GetRequiredService<ImportPetsDataService>();
    await importService.ImportDataIfNeededAsync();
    await importService.BackfillCatImagesAsync();
}

// Tạo thumbnail cho sản phẩm cũ chưa có (idempotent - không làm gì nếu đã đủ)
using (var scope = app.Services.CreateScope())
{
    var productRepo = scope.ServiceProvider.GetRequiredService<IProductRepo>();
    await productRepo.BackfillThumbnailsAsync();
    await productRepo.BackfillPetTypeAndCategoryAsync();
    await productRepo.BackfillLocalImagesAsync();
}

// Nạp bác sĩ, cẩm nang và dữ liệu mẫu cho Thú y thông minh (chỉ thêm phần còn thiếu)
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<PetCareSeedService>().SeedAsync();
}

// Index cho các collection mới (idempotent)
await EngagementIndexes.EnsureAsync(app.Services.GetRequiredService<MongoContext>());

// Dữ liệu mẫu cho Sự kiện, Voucher, Cộng đồng (chạy một lần)
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<EngagementSeedService>().SeedAsync();
}

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// CORS must be before other middleware
app.UseCors("AllowFrontend");

app.UseHttpsRedirection();

// Response Caching
app.UseResponseCaching();

app.UseRouting();

app.UseAuthentication();
app.RejectInvalidTokens();
app.UseAuthorization();

app.MapControllers();

// Run the app on the port assigned by Render (or default 5000)
var port = Environment.GetEnvironmentVariable("PORT") ?? "5000";
app.Urls.Add($"http://0.0.0.0:{port}");

app.Run();
