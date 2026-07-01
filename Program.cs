using ToolRequests.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddSingleton<ToolRequestStore>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<OrgApiOptions>(builder.Configuration.GetSection("OrgApi"));
builder.Services.AddHttpClient<OrgApiClient>();
builder.Services.AddHostedService<OrgDirectorySyncService>();
builder.Services.AddSingleton<DevelopmentEmailSender>();
builder.Services.AddSingleton<SmtpEmailSender>();
builder.Services.AddSingleton<IEmailSender>(provider =>
{
    var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>().Value;
    return options.Mode.Equals("Smtp", StringComparison.OrdinalIgnoreCase)
        ? provider.GetRequiredService<SmtpEmailSender>()
        : provider.GetRequiredService<DevelopmentEmailSender>();
});
builder.Services.AddSingleton<ApprovalNotificationService>();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseSession();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
