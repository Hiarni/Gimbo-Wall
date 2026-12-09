using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using GimboWall.Service;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(o => o.ServiceName = "GimboWall");
builder.Services.AddHostedService<Worker>();
var host = builder.Build();
host.Run();
