using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;
using GimboWall.Service;
using GimboWall.Common.IO;

// Before anything reads or writes the shared data folder; a planted link would redirect it into a user folder.
if (!DataFolderSecurity.Harden()) return 1;
#if !DEBUG
// Running as SYSTEM, a DLL swapped into a folder that normal users can write would run with full rights.
if (!SecureLocation.IsSecure(Environment.ProcessPath ?? "")) return 1;
#endif

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(o => o.ServiceName = "GimboWall");
// Removing hundreds of rules at a stop takes longer than the 30-second default; past it Windows is told "stopped" while the
// files are still in use, and an update replacing them fails. The setup waits as long (StopGimboWallService).
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromMinutes(3));
// Replaces the lifetime registered above (the last registration wins), so the worker can tell a Windows shutdown from a stop.
if (WindowsServiceHelpers.IsWindowsService()) builder.Services.AddSingleton<IHostLifetime, ShutdownLifetime>();
builder.Services.AddHostedService<Worker>();
var host = builder.Build();
host.Run();
return 0;
