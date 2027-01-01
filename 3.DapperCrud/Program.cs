using DapperCrud.Api.Auth;
using DapperCrud.Api.Common;
using DapperCrud.Api.Data;
using DapperCrud.Api.Repositories;
using DapperCrud.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- 1. Services (dependency injection container) ----------
builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IDepartmentRepository, DepartmentRepository>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<IReportService, ReportService>();

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddJwtAuth(builder.Configuration);
builder.Services.AddSwaggerWithJwt();

var app = builder.Build();

// ---------- 2. Middleware pipeline (the ORDER matters) ----------
app.UseExceptionHandler(); // first, so that it catches errors from everything below
app.UseStatusCodePages();  // ProblemDetails body for empty 401/403/404 responses

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    await app.SeedAdminAsync();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseAuthentication(); // who are you?      (reads the JWT and fills HttpContext.User)
app.UseAuthorization();  // are you allowed?  (checks [Authorize])
app.MapControllers();

app.Run();
