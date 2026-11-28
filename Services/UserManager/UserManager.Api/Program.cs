using UserManager.Api.Extensions;
using UserManager.Api.Identity;
using UserManager.Api.Middleware;
using UserManager.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services
       .AddApplication()
       .AddInfrastructure()
       .AddPersistence(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddAvatarStorage(builder.Configuration);
builder.Services.AddKeycloakAuthentication(builder.Configuration);
builder.AddObservability();

var app = builder.Build();

app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseMiddleware<ProvisionCurrentUserMiddleware>();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program;
