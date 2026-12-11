using Void.Api.Extensions;

var builder = WebApplication.CreateBuilder(args).AddHost();

var app = builder.Build().UseHost();

app.Run();