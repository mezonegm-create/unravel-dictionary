// Runs the update check and verified download exactly as the installed app's code does,
// against the live GitHub release. Usage: UpdateTest <appVersion> <dbVersion> <downloadDir>
using Unravel.Core.Updates;

var svc = new UpdateService();
var r = await svc.CheckAsync(Version.Parse(args[0]), Version.Parse(args[1]));
Console.WriteLine($"latest app {r.Manifest?.App?.Version}, database {r.Manifest?.Database?.Version}");
Console.WriteLine($"signature verified: {r.SignatureVerified}");
Console.WriteLine($"app update available: {r.AppUpdateAvailable}");
Console.WriteLine($"database update available: {r.DbUpdateAvailable}");
if (args.Length > 2 && r.AppUpdateAvailable)
{
    var f = await svc.DownloadVerifiedAsync(r.Manifest!.App!, args[2]);
    Console.WriteLine($"downloaded and verified: {f}");
}
return r.SignatureVerified ? 0 : 1;
