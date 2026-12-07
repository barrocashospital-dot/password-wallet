namespace Vault.Core.Storage;

public static class VaultStorage
{
    private const long MaxFileSize = 64L * 1024 * 1024;

    public static void SaveAtomic(string path, byte[] bytes)
    {
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }
        if (File.Exists(path))
            File.Replace(temp, path, path + ".bak");
        else
            File.Move(temp, path);
    }

    public static void CopyVerified(string source, string destination)
    {
        var bytes = Load(source);
        VaultFile.Parse(bytes);

        if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
            throw new IOException("A origem e o destino são o mesmo arquivo.");
        if (File.Exists(destination))
            throw new IOException("Já existe um arquivo no destino.");

        var temp = destination + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            if (!File.ReadAllBytes(temp).AsSpan().SequenceEqual(bytes))
                throw new IOException("A cópia saiu diferente do original.");
            File.Move(temp, destination);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public static byte[] Load(string path)
    {
        if (new FileInfo(path).Length > MaxFileSize)
            throw new CorruptVaultException("O arquivo do cofre é grande demais.");
        return File.ReadAllBytes(path);
    }
}
