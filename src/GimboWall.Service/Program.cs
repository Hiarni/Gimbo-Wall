using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using GimboWall.Service;
using GimboWall.Common.IO;

// Before anything reads or writes the shared data folder; a planted link would redirect it into a user folder.
if (!DataFolderSecurity.Harden()) return 1;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(o => o.ServiceName = "GimboWall");
builder.Services.AddHostedService<Worker>();
var host = builder.Build();
host.Run();
return 0;
