using System.IO;
using Vault.Core.Storage;

namespace Vault.App.Services;

public static class AppPaths
{
    public static string DefaultFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PasswordWallet");

    public static string KeyfilePathFor(DriveOption drive)
    {
        var folder = drive.IsSystem ? DefaultFolder : drive.Root;
        return Path.Combine(folder, Keyfile.FileName);
    }

    public static string NextFreeVaultPath(string name = "meu-cofre")
    {
        var path = Path.Combine(DefaultFolder, $"{name}.vault");
        for (var i = 2; File.Exists(path); i++)
            path = Path.Combine(DefaultFolder, $"{name}-{i}.vault");
        return path;
    }
}
