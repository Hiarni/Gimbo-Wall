using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using GimboWall.Service;
using GimboWall.Common.IO;

// Before anything reads or writes the shared data folder.
DataFolderSecurity.Harden();

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(o => o.ServiceName = "GimboWall");
builder.Services.AddHostedService<Worker>();
var host = builder.Build();
host.Run();
